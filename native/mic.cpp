#define NOMINMAX
#include <windows.h>
#include <audioenginebaseapo.h>
#include <audiomediatype.h>
#include <algorithm>
#include <cmath>
#include <new>
#include "voice.h"
#include <strsafe.h>
static HMODULE module;
static LONG objects;
static const CLSID id={0x24dfcddb,0x1ab2,0x4d23,{0xb3,0x96,0x4a,0x42,0x0c,0xc9,0xe2,0x91}};
static const GUID ieee={3,0,0x10,{0x80,0,0,0xaa,0,0x38,0x9b,0x71}};
// The writer controls only the mix bus. Never write captured mic samples to disk or shared memory.
struct Bus {
 volatile LONG64 head,stamp;
 volatile LONG epoch,block;
 volatile LONG64 voice;
 volatile LONG64 extra;
 int reserved[6];
 volatile float data[65536];
};
static_assert(offsetof(Bus,data)==64);
struct Reader {
 VoiceDsp dsp;
 double pos=-1; LONG epoch=0;
 bool mix(const Bus* b,const float* in,float* out,UINT frames,UINT channels,double rate,bool silent,LONG64 now){
  const LONG64 end=b?b->head:0, stamp=b?b->stamp:0;
  const bool active=b && stamp>0 && stamp<=now+30 && stamp>=now-180 && end>=1 && end<(1LL<<52);
  bool block=false;
  double step=48000./rate;
  if(active){
   LONG generation=b->epoch;
   if(epoch!=generation || pos<0)dsp.reset();
   if(epoch!=generation||pos<0||pos>end+8||end-pos>6000){pos=double(std::max(0LL,end-1920));epoch=generation;}
   // Compensate slow clock drift, leave ordinary packet jitter untouched.
   if(end-pos>3400)step*=1.002;
   if(end-pos<950)step*=.998;
   block=b->block!=0;
  } else pos=-1;
  if(!active){
   dsp.reset();
   if(silent)memset(out,0,sizeof(float)*frames*channels);
   else if(out!=in)memcpy(out,in,sizeof(float)*frames*channels);
   return !silent;
  }
  bool change=dsp.configure(block?0:b->voice,rate,b->extra);
  for(UINT f=0;f<frames;f++){
   float v=0;
   if(pos<end){
    auto index=(LONG64)pos;
    float a=b->data[index&65535],z=index+1<end?b->data[(index+1)&65535]:a;
    v=a+float(pos-index)*(z-a);pos+=step;
    if(!std::isfinite(v))v=0;
   }
   if(change){
    float x=0;
    if(!silent)for(UINT c=0;c<channels;c++)x+=in[f*channels+c];
    v+=dsp.process(x/channels);
   }
   for(UINT c=0;c<channels;c++){
    auto n=f*channels+c;
    out[n]=std::clamp((silent||block||change?0.f:in[n])+v,-1.f,1.f);
   }
  }
  return true;
 }
};
class Mic final: public IAudioProcessingObject,public IAudioProcessingObjectRT,public IAudioProcessingObjectConfiguration,public IAudioSystemEffects2{
 LONG refs=1; UINT channels=1; double rate=48000;const Bus* bus=nullptr;Reader r;
 static bool fmt(IAudioMediaType* m,UNCOMPRESSEDAUDIOFORMAT& f){
  return m&&SUCCEEDED(m->GetUncompressedAudioFormat(&f))&&f.guidFormatType==ieee&&f.dwBytesPerSampleContainer==4&&
   f.dwSamplesPerFrame>=1&&f.dwSamplesPerFrame<=64&&f.fFramesPerSecond>=8000&&f.fFramesPerSecond<=384000;
 }
public:
 class Identity final: public IUnknown {
  Mic& owner;
 public:
  explicit Identity(Mic& x):owner(x){}
  ULONG STDMETHODCALLTYPE AddRef() override{return InterlockedIncrement(&owner.refs);}
  ULONG STDMETHODCALLTYPE Release() override{LONG n=InterlockedDecrement(&owner.refs);if(!n)delete &owner;return n;}
  HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid,void** p) override{
   if(!p)return E_POINTER;
   if(iid==IID_IUnknown){*p=this;AddRef();return S_OK;}
   return owner.findInterface(iid,p);
  }
 } identity;
 IUnknown* controller;
 explicit Mic(IUnknown* outer):identity(*this),controller(outer?outer:&identity){InterlockedIncrement(&objects);}
 ~Mic(){UnlockForProcess();InterlockedDecrement(&objects);}
 ULONG STDMETHODCALLTYPE AddRef() override{return controller->AddRef();}
 ULONG STDMETHODCALLTYPE Release() override{return controller->Release();}
 HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid,void** p) override{return controller->QueryInterface(iid,p);}
 HRESULT findInterface(REFIID iid,void** p) {
  if(!p)return E_POINTER;*p=nullptr;
  if(iid==__uuidof(IAudioProcessingObject))*p=static_cast<IAudioProcessingObject*>(this);
  if(iid==__uuidof(IAudioProcessingObjectRT))*p=static_cast<IAudioProcessingObjectRT*>(this);
  if(iid==__uuidof(IAudioProcessingObjectConfiguration))*p=static_cast<IAudioProcessingObjectConfiguration*>(this);
  if(iid==__uuidof(IAudioSystemEffects)||iid==__uuidof(IAudioSystemEffects2))*p=static_cast<IAudioSystemEffects2*>(this);
  if(!*p)return E_NOINTERFACE;AddRef();return S_OK;
 }
 HRESULT STDMETHODCALLTYPE GetEffectsList(GUID** list,UINT* n,HANDLE) override{
  if(!list||!n)return E_POINTER;*n=0;*list=(GUID*)CoTaskMemAlloc(sizeof(GUID));if(!*list)return E_OUTOFMEMORY;
  **list=id;*n=1;return S_OK;
 }
 HRESULT STDMETHODCALLTYPE GetRegistrationProperties(APO_REG_PROPERTIES** p) override{
  if(!p)return E_POINTER;*p=(APO_REG_PROPERTIES*)CoTaskMemAlloc(sizeof(APO_REG_PROPERTIES));if(!*p)return E_OUTOFMEMORY;
  **p={id,APO_FLAG(APO_FLAG_DEFAULT|APO_FLAG_INPLACE),L"Ripple Mic",L"Ripple",1,0,1,1,1,1,UINT_MAX,1,{__uuidof(IAudioProcessingObject)}};return S_OK;
 }
 HRESULT STDMETHODCALLTYPE GetLatency(HNSTIME* t) override{if(!t)return E_POINTER;*t=0;return S_OK;}
 HRESULT STDMETHODCALLTYPE Initialize(UINT32,BYTE*) override{return S_OK;}
 HRESULT STDMETHODCALLTYPE Reset() override{r={};return S_OK;}
 HRESULT STDMETHODCALLTYPE GetInputChannelCount(UINT32* n) override{if(!n)return E_POINTER;*n=channels;return S_OK;}
 HRESULT STDMETHODCALLTYPE IsInputFormatSupported(IAudioMediaType* other,IAudioMediaType* req,IAudioMediaType** result) override{
  if(!result)return E_POINTER;*result=nullptr;UNCOMPRESSEDAUDIOFORMAT f{},g{};
  if(!fmt(req,f))return APOERR_FORMAT_NOT_SUPPORTED;
  if(other&&(!fmt(other,g)||f.dwSamplesPerFrame!=g.dwSamplesPerFrame||f.fFramesPerSecond!=g.fFramesPerSecond))return APOERR_FORMAT_NOT_SUPPORTED;
  req->AddRef();*result=req;return S_OK;
 }
 HRESULT STDMETHODCALLTYPE IsOutputFormatSupported(IAudioMediaType* a,IAudioMediaType* b,IAudioMediaType** c) override{return IsInputFormatSupported(a,b,c);}
 UINT32 STDMETHODCALLTYPE CalcInputFrames(UINT32 n) override{return n;}
 UINT32 STDMETHODCALLTYPE CalcOutputFrames(UINT32 n) override{return n;}
 HRESULT STDMETHODCALLTYPE LockForProcess(UINT32 ni,APO_CONNECTION_DESCRIPTOR** i,UINT32 no,APO_CONNECTION_DESCRIPTOR** o) override{
  if(ni!=1||no!=1||!i||!o||!*i||!*o)return E_INVALIDARG;
  UNCOMPRESSEDAUDIOFORMAT f{},g{};
  if(!fmt((*i)->pFormat,f)||!fmt((*o)->pFormat,g)||f.dwSamplesPerFrame!=g.dwSamplesPerFrame||f.fFramesPerSecond!=g.fFramesPerSecond)return APOERR_INVALID_CONNECTION_FORMAT;
  UnlockForProcess();channels=f.dwSamplesPerFrame;rate=f.fFramesPerSecond;r.dsp.reset();r.pos=-1;
  wchar_t path[MAX_PATH]={};
  if(GetModuleFileNameW(module,path,MAX_PATH)>=MAX_PATH)return S_OK;
  auto tail=wcsrchr(path,L'\\');if(!tail||FAILED(StringCchCopyW(tail+1,MAX_PATH-(tail-path)-1,L"bus.bin")))return S_OK;
  HANDLE file=CreateFileW(path,GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_WRITE|FILE_SHARE_DELETE,nullptr,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,nullptr);
  if(file!=INVALID_HANDLE_VALUE){
   HANDLE map=CreateFileMappingW(file,nullptr,PAGE_READONLY,0,0,nullptr);
   if(map){bus=(const Bus*)MapViewOfFile(map,FILE_MAP_READ,0,0,sizeof(Bus));CloseHandle(map);}
   CloseHandle(file);
  }
  return S_OK;
 }
 HRESULT STDMETHODCALLTYPE UnlockForProcess() override{if(bus){UnmapViewOfFile(bus);bus=nullptr;}return S_OK;}
 void STDMETHODCALLTYPE APOProcess(UINT32 ni,APO_CONNECTION_PROPERTY** ip,UINT32 no,APO_CONNECTION_PROPERTY** op) override{
  if(ni!=1||no!=1||!ip||!op||!*ip||!*op)return;
  auto i=*ip,o=*op;auto frames=i->u32ValidFrameCount;auto flags=i->u32BufferFlags;
  o->u32ValidFrameCount=frames;
  if(flags==BUFFER_INVALID||!frames||!o->pBuffer){o->u32BufferFlags=flags;return;}
  o->u32BufferFlags=r.mix(bus,(const float*)i->pBuffer,(float*)o->pBuffer,frames,channels,rate,flags==BUFFER_SILENT||!i->pBuffer,GetTickCount64())?BUFFER_VALID:BUFFER_SILENT;
 }
};
struct Factory final:IClassFactory{
 LONG refs=1;
 Factory(){InterlockedIncrement(&objects);}
 ~Factory(){InterlockedDecrement(&objects);}
 ULONG STDMETHODCALLTYPE AddRef() override{return InterlockedIncrement(&refs);}
 ULONG STDMETHODCALLTYPE Release() override{auto n=InterlockedDecrement(&refs);if(!n)delete this;return n;}
 HRESULT STDMETHODCALLTYPE QueryInterface(REFIID i,void** p) override{
  if(!p)return E_POINTER;*p=nullptr;if(i!=IID_IUnknown&&i!=IID_IClassFactory)return E_NOINTERFACE;*p=this;AddRef();return S_OK;
 }
 HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer,REFIID i,void** p) override{
  if(outer&&i!=IID_IUnknown)return CLASS_E_NOAGGREGATION;
  auto a=new(std::nothrow) Mic(outer);if(!a)return E_OUTOFMEMORY;
  HRESULT h=a->identity.QueryInterface(i,p);a->identity.Release();return h;
 }
 HRESULT STDMETHODCALLTYPE LockServer(BOOL b) override{InterlockedExchangeAdd(&objects,b?1:-1);return S_OK;}
};
STDAPI DllGetClassObject(REFCLSID c,REFIID i,void** p){
 if(c!=id)return CLASS_E_CLASSNOTAVAILABLE;auto f=new(std::nothrow) Factory;if(!f)return E_OUTOFMEMORY;
 auto h=f->QueryInterface(i,p);f->Release();return h;
}
extern "C" __declspec(dllexport) int RippleVoiceV2(){return 2;}
extern "C" __declspec(dllexport) int RippleVoiceV1(){return 1;}
STDAPI DllCanUnloadNow(){return objects?S_FALSE:S_OK;}
BOOL WINAPI DllMain(HMODULE m,DWORD reason,LPVOID){if(reason==DLL_PROCESS_ATTACH)module=m;return TRUE;}
#ifdef TEST_READER
#include "guard.h"
#include <cassert>
int main(){
 Factory parent;IUnknown* inner=nullptr;IAudioProcessingObject* apo=nullptr;
 assert(parent.CreateInstance(&parent,IID_IUnknown,(void**)&inner)==S_OK);
 assert(inner->QueryInterface(__uuidof(IAudioProcessingObject),(void**)&apo)==S_OK);
 assert(parent.refs==2);apo->Release();assert(parent.refs==1);inner->Release();
 static Bus b{}; b.head=1920;b.stamp=500;b.epoch=1;
 for(auto& x:b.data)x=.25f;
 static Reader r;float io[960];for(auto& x:io)x=.9f;
 r.mix(&b,io,io,480,2,48000,false,500);assert(io[0]==1&&io[959]==1);
 b.block=1;r.mix(&b,io,io,480,2,48000,false,510);assert(io[0]==.25f&&io[959]==.25f);
 io[0]=.45f;r.mix(&b,io,io,480,2,48000,false,800);assert(io[0]==.45f);
 b.epoch=2;b.stamp=810;r.mix(&b,nullptr,io,441,1,44100,true,810);assert(io[440]==.25f);
 b.head=-1;r.mix(&b,nullptr,io,441,1,44100,true,810);assert(io[0]==0);
 // Pitch changes the microphone only. The injected stream stays at .25.
 b.head=1920;b.block=0;b.voice=(0x5256LL<<48)|(100LL<<32)|(10LL<<8)|19;
 int crossings=0; float prior=0;
 for(int n=0;n<100;n++){
  for(int j=0;j<480;j++)io[j]=.2f*std::sin(6.283185307f*220*(n*480+j)/48000);
  b.head+=480;
  r.mix(&b,io,io,480,1,48000,false,810);
  for(int j=0;j<480;j++){
   assert(std::isfinite(io[j]) && io[j]>.04f && io[j]<.46f);
   if(n>=10 && prior<=.25f && io[j]>.25f)crossings++;
   prior=io[j];
  }
 }
 assert(crossings>278 && crossings<317);
 b.block=1; r.mix(&b,io,io,480,1,48000,false,810);assert(io[479]==.25f);
 b.block=0;b.voice=0;r.mix(&b,io,io,480,1,48000,false,810);assert(io[479]==.5f);
 // Verify the sender against the real APO reader, with the mixer stalled.
 static SendBuffer sb{};sb.head=1920;sb.epoch=1;
 {
  SendGuard guard(&sb);assert(guard.start());
  guard.write(nullptr,true);
  static Reader probe;
  for(int n=0;n<35;n++){
   Sleep(10);
   float input=.125f,output=.125f;
   static Bus snapshot{};
   snapshot.stamp=sb.stamp;snapshot.block=sb.block;snapshot.epoch=sb.epoch;snapshot.head=sb.head;
   probe.mix(&snapshot,&input,&output,1,1,48000,false,GetTickCount64());
   assert(output==0.f);
  }
  guard.write(nullptr,false);assert(sb.block==0);
 }
 return 0;
}
#endif
