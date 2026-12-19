// Original GuitarDSP phase-vocoder rack with selectable short synthesis anchor.
// FFT implementation: Signalsmith Linear 0.6.6 (MIT). No Signalsmith Stretch code.
#include <algorithm>
#include <array>
#include <cmath>
#include <complex>
#include <cstring>
#include <stdexcept>
#include <vector>
#include "signalsmith-linear/fft.h"
#define API extern "C" __declspec(dllexport)
static constexpr double pi=3.14159265358979323846;
struct Voice {
 bool shifted=false,initialised=false;
 std::vector<float> phase,overlap;
 Voice(int n,int s):phase(n/2+1),overlap(s*2){}
};
struct PitchProcessor {
 int offset,anchor;bool fast;
 int size,synthesis,hop,write=0,read=0,since=0;bool running=false;
 signalsmith::linear::Pow2FFT<float> fft;
 std::vector<float> input,window,weight,lastPhase,inputFrequency,inputMagnitude,inputCentre;
 std::vector<int> nearestPeak,peaks;
 std::vector<std::complex<float>> time,spectrum,original;
 std::vector<Voice> voices;
 PitchProcessor(int n,int s,int response=0):fast(response!=0),size(n),synthesis(s),hop(s/2),fft(n),input(n),window(n),weight(s),lastPhase(n/2+1),inputFrequency(n/2+1),inputMagnitude(n/2+1),inputCentre(n/2+1),nearestPeak(n/2+1),time(n),spectrum(n),original(n){
  peaks.reserve(n/2+1);voices.reserve(4);for(int v=0;v<4;v++)voices.emplace_back(n,s);
  anchor=std::min(response==2?7*n/8:response==1?3*n/4:n/2,n-s/2);offset=anchor-s/2;
  for(int i=0;i<n;i++)window[i]=float(.5-.5*std::cos(2*pi*i/n));
  // Quality reconstructs the centre; rapid reconstructs a later, bounded region
  // of the same long analysis. Its phase anchor must follow that region, too.
  for(int i=0;i<s;i++)weight[i]=float((.5-.5*std::cos(2*pi*i/s))/window[offset+i]/(s/(2.0*hop)));
 }
 int latency()const{return size-1-offset;}
 void reset(){std::fill(input.begin(),input.end(),0);clearPhases();write=read=since=0;running=false;}
 void clearPhases(){std::fill(lastPhase.begin(),lastPhase.end(),0);for(auto&v:voices){v.shifted=false;v.initialised=false;std::fill(v.phase.begin(),v.phase.end(),0);std::fill(v.overlap.begin(),v.overlap.end(),0);}}
 void transform(const float* semitones,const float* gains){
  for(int k=0;k<size;k++)time[k]={input[(write+k)%size]*window[k],0};fft.fft(time.data(),original.data());
  const double angle=2*pi/size;
  for(int k=0;k<=size/2;k++){
   float p=std::arg(original[k]);double error=p-lastPhase[k]-angle*k*hop;
   error-=2*pi*std::round(error/(2*pi));lastPhase[k]=p;
   inputMagnitude[k]=std::abs(original[k])/size;inputFrequency[k]=inputMagnitude[k]>1e-12f?float(k+error/(angle*hop)):float(k);
   inputCentre[k]=float(std::remainder(double(p)+(fast?angle*k*anchor:pi*k),2*pi));
  }
  peaks.clear();
  if(inputMagnitude[0]>=inputMagnitude[1])peaks.push_back(0);
  for(int k=1;k<size/2;k++)if(inputMagnitude[k]>=inputMagnitude[k-1] && inputMagnitude[k]>inputMagnitude[k+1])peaks.push_back(k);
  if(inputMagnitude[size/2]>=inputMagnitude[size/2-1])peaks.push_back(size/2);
  if(peaks.empty())peaks.push_back(0);
  int peakIndex=0;
  for(int k=0;k<=size/2;k++){while(peakIndex+1<int(peaks.size()) && k>(peaks[peakIndex]+peaks[peakIndex+1])/2)peakIndex++;nearestPeak[k]=peaks[peakIndex];}
  for(int index=0;index<4;index++){
   if(gains[index]<.00001f || !voices[index].shifted)continue;
   auto&v=voices[index];double ratio=std::pow(2.0,semitones[index]/12.0);
   for(int k=0;k<=size/2;k++)v.phase[k]=v.initialised?float(std::remainder(v.phase[k]+inputFrequency[k]*ratio*angle*hop,2*pi)):inputCentre[k];
   v.initialised=true;std::fill(spectrum.begin(),spectrum.end(),std::complex<float>{});
   // Identity phase locking: preserve each partial's relative bin phases at the
   // analysis centre. Independent destination phases caused cancellation in a
   // short synthesis window, particularly while the pitch was moving.
   for(int k=0;k<=size/2;k++){
    int destination=int(std::round(k*ratio));if(destination>size/2)continue;int peak=nearestPeak[k];
    float phase=v.phase[peak]+inputCentre[k]-inputCentre[peak]+(fast?float(std::remainder(-angle*destination*anchor,2*pi)):float((destination&1)?pi:0));
    spectrum[destination]+=std::polar(inputMagnitude[k],phase);
   }
   for(int k=1;k<size/2;k++)spectrum[size-k]=std::conj(spectrum[k]);
   spectrum[0].imag(0);spectrum[size/2].imag(0);fft.ifft(spectrum.data(),time.data());
   for(int k=0;k<synthesis;k++)v.overlap[(read+k)%(synthesis*2)]+=time[offset+k].real()*weight[k];
  }
 }
 void process(const float*i,float*o,int count,const float*semitones,const float*gains){
  bool active=false;for(int v=0;v<4;v++)active|=gains[v]>.00001f && (std::abs(semitones[v])>=.001f || voices[v].shifted);
  if(active && !running)clearPhases();running=active;
  for(int v=0;v<4;v++){if(gains[v]<.00001f){voices[v].shifted=false;voices[v].initialised=false;}else if(std::abs(semitones[v])>=.001f)voices[v].shifted=true;}
  for(int n=0;n<count;n++){
   input[write]=i[n];if(++write==size)write=0;
   if(++since==hop){since=0;if(active)transform(semitones,gains);}
   int dryAt=(write-1-latency()+size)%size;float dry=input[dryAt],value=0;
   for(int v=0;v<4;v++){value+=gains[v]*(!voices[v].shifted?dry:voices[v].overlap[read]);voices[v].overlap[read]=0;}
   o[n]=value;if(++read==synthesis*2)read=0;
  }
 }
};
API int gp_abi_version() noexcept{return 3;}
API PitchProcessor* gp_open_profile(int window,int synthesis,int response,char*error,int length) noexcept{
 try{if(window<512 || window>32768 || (window&(window-1)) || synthesis<128 || synthesis>=window || (synthesis&(synthesis-1)) || response<0 || response>2)throw std::runtime_error("Invalid pitch windows or response");return new PitchProcessor(window,synthesis,response);}
 catch(const std::exception&e){if(error && length>0){auto n=std::min(std::strlen(e.what()),size_t(length-1));std::memcpy(error,e.what(),n);error[n]=0;}}catch(...){}return nullptr;
}
API PitchProcessor* gp_open(int window,int synthesis,char*error,int length) noexcept{return gp_open_profile(window,synthesis,0,error,length);}
API void gp_close(PitchProcessor*p) noexcept{delete p;}
API int gp_latency(PitchProcessor*p) noexcept{return p?p->latency():-1;}
API int gp_reset(PitchProcessor*p) noexcept{if(!p)return -1;p->reset();return 0;}
API int gp_rack(PitchProcessor*p,const float*i,float*o,int count,const float*semitones,const float*gains) noexcept{
 if(!p || !i || !o || !semitones || !gains || count<0 || count>8192)return -1;
 for(int v=0;v<4;v++)if(!std::isfinite(semitones[v]) || std::abs(semitones[v])>72 || !std::isfinite(gains[v]) || gains[v]<0 || gains[v]>1.001f)return -1;
 try{p->process(i,o,count,semitones,gains);return 0;}catch(...){return -1;}
}
API int gp_process(PitchProcessor*p,const float*i,float*o,int count,float semitones) noexcept{
 const float shifts[]={semitones,0,0,0},gains[]={1,0,0,0};return gp_rack(p,i,o,count,shifts,gains);
}
