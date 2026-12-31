#pragma once
#include <algorithm>
#include <cmath>
#include <cstdint>

// One processor per capture stream. Fixed storage, no callbacks, locking or
// allocation in process(). Only control words cross the shared bus.
class VoiceDsp {
    static constexpr int mask = 65535;
    float history[mask+1]{};
    int head=0, valid=0, fade=0, fadeLength=1;
    double lag=0, next=0, step=0;
    float phase=0, bass=0, high=0, telephone=0, carrier=0, wet=0;
    float color=0, robot=0, echo=0, gain=1, lowpass=0, radioLow=0, radioHigh=0;
    float rotation=0;
    int delay=1, span=0;
    bool radio=false;
    uint64_t control=0, settings=0;
    float lowGain=1,midGain=1,highGain=1,gate=0,comp=0,room=0,mix=1,clean=0;
    float envelope=0,opening=1,eqLow=0,eqHigh=0,release=0,attack=0;
    float sample(int offset) const {
        return offset>=0 && offset<valid ? history[(head-offset)&mask] : 0.f;
    }
    float read(double offset) const {
        int i=int(offset);
        return sample(i)+float(offset-i)*(sample(i+1)-sample(i));
    }
    // Relocate a moving read head to a similar cycle, then crossfade.
    // Search only decimated past samples, with a bounded cost per splice.
    double match(int from, int to) const {
        if(valid<span*3) return to;
        int best=to;
        float minimum=1.e30f;
        int stride=std::max(1,span/240);
        for(int at=to-span/4;at<=to+span/4;at+=stride){
            float error=0;
            for(int k=0;k<32;k++){
                float d=sample(from+k*stride*2)-sample(at+k*stride*2);
                error+=d*d;
            }
            if(error<minimum){minimum=error;best=at;}
        }
        return best;
    }
public:
    void reset() {
        valid=head=fade=0;
        control=settings=0;
        envelope=eqLow=eqHigh=0;opening=1;
        phase=bass=high=telephone=carrier=wet=0;
    }
    bool configure(uint64_t word, double rate, uint64_t extra=0) {
        if((word>>48)!=0x5256 || rate<8000 || rate>192000){reset();return false;}
        if(word==control && settings==extra)return true;
        settings=extra;
        auto level=[extra](int n){return std::min(100,int((extra>>n)&255))*.01f;};
        auto eq=[extra](int n){return extra?std::pow(10.f,(std::min(24,int((extra>>n)&255))-12)*.05f):1.f;};
        lowGain=eq(0);midGain=eq(8);highGain=eq(16);
        gate=level(24)*level(24)*.06f;comp=level(32);room=level(40)*.24f;
        mix=extra?level(48):1.f;clean=level(56);
        release=float(std::exp(-1./(.065*rate)));attack=float(1.-std::exp(-1./(.003*rate)));
        const int semitones=std::clamp(int(word&255)-12,-9,9);
        const double target=1.-std::exp2(semitones/12.);
        span=int(rate*.024);
        if(!control || target!=step) {
            step=target;
            lag=step<0?1.5*span:.5*span;
            fade=0;
        }
        control=word;
        fadeLength=std::max(1,int(rate*.004));
        color=std::clamp((int((word>>8)&255)-10)*.075f,-.75f,.75f);
        robot=std::min(100,int((word>>16)&255))*.01f;
        echo=std::min(100,int((word>>24)&255))*.0055f;
        gain=std::min(150,int((word>>32)&255))*.01f;
        radio=(word>>40)&1;
        delay=int(rate*.169);
        rotation=float(6.283185307*82/rate);
        lowpass=float(1.-std::exp(-6.283185307*720/rate));
        radioLow=float(1.-std::exp(-6.283185307*320/rate));
        radioHigh=float(1.-std::exp(-6.283185307*3150/rate));
        return true;
    }
    float process(float in) {
        if(!std::isfinite(in))in=0;
        head=(head+1)&mask;
        valid=std::min(mask+1,valid+1);
        const float dry=std::clamp(in,-1.f,1.f);
        // Feedback remains bounded, even when reading an aliased input/output buffer.
        envelope=std::max(envelope*release,std::abs(dry));
        float target=envelope<gate?0.f:1.f-clean*std::max(0.f,1.f-envelope/.016f);
        opening+=(target-opening)*(target>opening?attack:1.f-release);
        float reflections=room*(sample(delay/5)+.55f*sample(delay/3)+.28f*sample(delay/2));
        history[head]=dry*opening+echo*sample(delay)+reflections;
        float x=history[head];
        if(step!=0) {
            if(!fade && (lag<span*.3 || lag>span*1.7)){
                next=match(int(lag),int(lag)+(step<0?span:-span));
                fade=fadeLength;
            }
            x=read(lag);
            lag+=step;
            if(fade){
                x+=(read(next)-x)*(1.f-float(fade)/fadeLength);
                next+=step;
                if(!--fade)lag=next;
            }
        }
        bass+=lowpass*(x-bass);
        x+=color*(x-2*bass);
        if(robot>0){
            phase+=rotation;
            if(phase>=6.283185307f)phase-=6.283185307f;
            x*=1.f-robot+robot*1.4f*std::sin(phase);
        }
        if(radio){
            high+=radioLow*(x-high);
            telephone+=radioHigh*(x-high-telephone);
            x=telephone*3.f/(1.f+3.f*std::abs(telephone));
        }
        eqLow+=radioLow*(x-eqLow);
        eqHigh+=radioHigh*(x-eqHigh);
        x=eqLow*lowGain+(eqHigh-eqLow)*midGain+(x-eqHigh)*highGain;
        x/=1.f+comp*std::max(0.f,envelope-.17f)*3.f;
        x=dry+(x-dry)*mix;
        wet=std::min(1.f,wet+1.f/fadeLength);
        return std::clamp(x*gain*wet,-1.f,1.f);
    }
};
