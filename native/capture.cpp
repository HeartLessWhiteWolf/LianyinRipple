#define NOMINMAX
#include <windows.h>
#include <audioclient.h>
#include <mmdeviceapi.h>
#include <audioclientactivationparams.h>
#include <wrl.h>
#include <vector>
#include <algorithm>
using namespace Microsoft::WRL;
struct Activation final : RuntimeClass<RuntimeClassFlags<ClassicCom>, IActivateAudioInterfaceCompletionHandler,FtmBase>{
 HANDLE done=CreateEventW(nullptr,TRUE,FALSE,nullptr);
 HRESULT result=E_PENDING; ComPtr<IAudioClient> audio;
 ~Activation(){CloseHandle(done);}
 HRESULT STDMETHODCALLTYPE ActivateCompleted(IActivateAudioInterfaceAsyncOperation* op) override{
  ComPtr<IUnknown> unk; HRESULT hr;
  result=op->GetActivateResult(&hr,&unk);
  if(SUCCEEDED(result))result=FAILED(hr)?hr:unk.As(&audio);
  SetEvent(done);return S_OK;
 }
};
struct Tap{
 ComPtr<IAudioClient> audio;ComPtr<IAudioCaptureClient> capture;
 HANDLE ready=CreateEventW(nullptr,FALSE,FALSE,nullptr);
 ~Tap(){if(audio)audio->Stop();CloseHandle(ready);}
 HRESULT open(DWORD pid){
  AUDIOCLIENT_ACTIVATION_PARAMS a{};
  a.ActivationType=AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK;
  a.ProcessLoopbackParams.TargetProcessId=pid;
  a.ProcessLoopbackParams.ProcessLoopbackMode=PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE;
  PROPVARIANT pv{};pv.vt=VT_BLOB;pv.blob={sizeof(a),(BYTE*)&a};
  auto job=Make<Activation>();ComPtr<IActivateAudioInterfaceAsyncOperation> op;
  HRESULT hr=ActivateAudioInterfaceAsync(VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK,__uuidof(IAudioClient),&pv,job.Get(),&op);
  if(FAILED(hr))return hr;
  if(WaitForSingleObject(job->done,5000)!=WAIT_OBJECT_0)return HRESULT_FROM_WIN32(ERROR_TIMEOUT);
  if(FAILED(job->result))return job->result;
  audio=job->audio;
  WAVEFORMATEX f={WAVE_FORMAT_PCM,2,48000,192000,4,16,0};
  hr=audio->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_LOOPBACK|AUDCLNT_STREAMFLAGS_EVENTCALLBACK|AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM,200000,0,&f,nullptr);
  if(FAILED(hr))return hr;
  hr=audio->GetService(IID_PPV_ARGS(&capture));if(FAILED(hr))return hr;
  hr=audio->SetEventHandle(ready);return FAILED(hr)?hr:audio->Start();
 }
};
#define API extern "C" __declspec(dllexport)
API HRESULT OpenTap(DWORD pid,Tap** out){
 if(!pid||!out)return E_INVALIDARG;
 auto t=new(std::nothrow) Tap;if(!t)return E_OUTOFMEMORY;
 auto hr=t->open(pid);if(FAILED(hr))delete t;else *out=t;return hr;
}
API int Pull(Tap* t,float* dst,int cap){
 if(!t||!dst||cap<=0)return E_INVALIDARG;
 int i=0;
 while(i<cap){
  UINT frames=0;HRESULT hr=t->capture->GetNextPacketSize(&frames);
  if(FAILED(hr))return hr;
  if(frames==0||frames>UINT(cap-i))break;
  BYTE* data=nullptr;DWORD flags=0;
  hr=t->capture->GetBuffer(&data,&frames,&flags,nullptr,nullptr);
  if(FAILED(hr))return hr;
  if(hr==AUDCLNT_S_BUFFER_EMPTY)break;
  if(frames>UINT(cap-i)){t->capture->ReleaseBuffer(frames);return E_BOUNDS;}
  auto s=(short*)data;
  for(UINT j=0;j<frames;j++)dst[i++]=(!s||(flags&AUDCLNT_BUFFERFLAGS_SILENT))?0.f:(int(s[2*j])+s[2*j+1])/65536.f;
  t->capture->ReleaseBuffer(frames);
 }
 return i;
}
API void CloseTap(Tap* t){delete t;}
API HANDLE ClockStart(){
 auto h=CreateWaitableTimerExW(nullptr,nullptr,CREATE_WAITABLE_TIMER_HIGH_RESOLUTION,TIMER_ALL_ACCESS);
 LARGE_INTEGER due;due.QuadPart=-100000;
 if(h&&!SetWaitableTimer(h,&due,10,nullptr,nullptr,FALSE)){CloseHandle(h);return nullptr;}return h;
}

#include "guard.h"
API SendGuard* OpenSender(SendBuffer* bus){
 auto g=new(std::nothrow) SendGuard(bus);
 if(!g || !g->start()){delete g;return nullptr;}
 return g;
}
API void WriteSender(SendGuard* g,const float* data,int block){g->write(data,block!=0);}
API void CloseSender(SendGuard* g){delete g;}

// RAW bypasses RippleMic's SFX. Never fall back to a mixed capture stream.
API HRESULT OpenMonitor(const wchar_t* endpoint,Tap** out,int mode){
 if(!out||!endpoint)return E_INVALIDARG;
 *out=nullptr;
 ComPtr<IMMDeviceEnumerator> devices;
 HRESULT hr=CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&devices));
 if(FAILED(hr))return hr;
 ComPtr<IMMDevice> device;
 hr=devices->GetDevice(endpoint,&device);
 if(FAILED(hr))return hr;
 ComPtr<IAudioClient2> client;
 hr=device->Activate(__uuidof(IAudioClient2),CLSCTX_INPROC_SERVER,nullptr,&client);
 if(FAILED(hr))return hr;
 AudioClientProperties props{};
 props.cbSize=sizeof(props);props.eCategory=AudioCategory_Other;props.Options=AUDCLNT_STREAMOPTIONS_RAW;
 if(mode!=2)hr=client->SetClientProperties(&props);
 if(FAILED(hr))return hr;
 WAVEFORMATEX fmt={WAVE_FORMAT_IEEE_FLOAT,1,16000,64000,4,32,0};
 if(mode){fmt.nSamplesPerSec=48000;fmt.nAvgBytesPerSec=192000;}
 hr=client->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_EVENTCALLBACK|
      AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM|AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,1000000,0,&fmt,nullptr);
 if(FAILED(hr))return hr;
 auto t=new(std::nothrow) Tap;
 if(!t)return E_OUTOFMEMORY;
 t->audio=client;
 hr=client->GetService(IID_PPV_ARGS(&t->capture));
 if(SUCCEEDED(hr))hr=client->SetEventHandle(t->ready);
 if(SUCCEEDED(hr))hr=client->Start();
 if(FAILED(hr))delete t;else *out=t;
 return hr;
}
API int ReadRawMic(Tap* t,float* dst,int cap){
 if(!t||!dst||cap<=0)return E_INVALIDARG;
 if(WaitForSingleObject(t->ready,100)==WAIT_FAILED)return E_FAIL;
 int total=0;
 while(total<cap){
  UINT frames=0;HRESULT hr=t->capture->GetNextPacketSize(&frames);
  if(FAILED(hr))return hr;
  if(!frames)break;
  if(frames>UINT(cap-total))return total?total:E_BOUNDS;
  BYTE* data=nullptr;DWORD flags=0;
  hr=t->capture->GetBuffer(&data,&frames,&flags,nullptr,nullptr);
  if(FAILED(hr))return hr;
  if(hr==AUDCLNT_S_BUFFER_EMPTY)break;
  if(frames>UINT(cap-total)){t->capture->ReleaseBuffer(frames);return E_BOUNDS;}
  if(!data||(flags&AUDCLNT_BUFFERFLAGS_SILENT))std::fill_n(dst+total,frames,0.f);
  else memcpy(dst+total,data,frames*sizeof(float));
  hr=t->capture->ReleaseBuffer(frames);
  if(FAILED(hr))return hr;
  total+=frames;
 }
 return total;
}

#include "voice.h"
// Short, in-memory audition only. Never write the audition to the mix bus.
API void PreviewVoice(float* samples,int count,LONG64 control){
 VoiceDsp dsp;
 if(!samples || !dsp.configure(control,16000))return;
 for(int i=0;i<count;i++)samples[i]=dsp.process(samples[i]);
}

API HRESULT OpenRaw(const wchar_t* endpoint,Tap** out){return OpenMonitor(endpoint,out,0);}
API VoiceDsp* CreateMonitor(){ return new(std::nothrow) VoiceDsp; }
API void FreeMonitor(VoiceDsp* dsp){delete dsp;}
API void ProcessMonitor(VoiceDsp* dsp,float* data,int count,LONG64 word,LONG64 extra,int rate){
 if(dsp && data && dsp->configure(word,rate,extra))
  for(int i=0;i<count;++i)data[i]=dsp->process(data[i]);
}
