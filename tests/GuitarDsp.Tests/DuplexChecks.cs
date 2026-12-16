using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;

static class DuplexChecks
{
    private static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    public static void Run(Action<string,Action> test)
    {
        test("reserve moves to prepared audio without increasing ordinary endpoint inventory",()=>{
            foreach(int input in new[]{44100,48000,96000})foreach(int output in new[]{44100,48000,96000})foreach(int reserve in new[]{0,10,20,40,80}) {
                int ip=input/100,op=output/100,capacity=(int)Math.Ceiling(output*.022);
                var old=AudioBufferPlan.Create(input,48000,output,ip,op,capacity,reserve);
                var split=DuplexBufferPlan.Create(input,48000,output,ip,op,capacity,reserve);
                double equivalent=split.CaptureTargetFrames+(double)split.WetTargetFrames*input/output;
                Check(Math.Abs(equivalent-old.CaptureTargetFrames)<=1.01,"Additional steady inventory "+input+"/"+output);
                Check(split.InitialWetFrames==split.WetTargetFrames+split.RenderTargetFrames && split.RenderTargetFrames<=capacity,"Priming/driver capacity");
            }
        });
        test("SPSC wrap, ownership, saturation and zero-allocation transfers",()=>{
            var q=new SpscAudioQueue(5);Check(q.Capacity==8,"Power-of-two capacity");
            for(int n=0;n<8;n++)Check(q.TryPush(n),"Early full");Check(!q.TryPush(9) && q.Dropped==1,"Overflow not recorded");
            for(int n=0;n<8;n++){Check(q.TryPop(out var value) && value==n,"Overwrite/order corruption");}
            Check(!q.TryPop(out _),"Underflow read");
            var l=new float[3];var r=new float[3];var a=new float[3];var b=new float[3];
            for(int n=0;n<3;n++){l[n]=n+1;r[n]=-l[n];}
            for(int i=0;i<100;i++){Check(q.TryWrite(l,r,3),"Write");Check(q.Read(a,b,3)==3,"Read");}
            long start=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<10000;i++){q.TryWrite(l,r,3);q.Read(a,b,3);}
            Check(GC.GetAllocatedBytesForCurrentThread()==start && l.SequenceEqual(a) && r.SequenceEqual(b),"Allocation/stereo separation");
        });
        test("SPSC simultaneous producer and consumer keep every stereo frame",()=>{
            var q=new SpscAudioQueue(128);using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            const int total=200000;
            var producer=Task.Run(()=>{
                var l=new float[29];var r=new float[29];
                for(int at=0;at<total;){stop.Token.ThrowIfCancellationRequested();int n=Math.Min(29,total-at);
                    for(int i=0;i<n;i++){l[i]=at+i;r[i]=-l[i];}
                    if(q.TryWrite(l,r,n))at+=n;else Thread.Yield();
                }
            });
            var consumer=Task.Run(()=>{
                var l=new float[17];var r=new float[17];
                try {for(int at=0;at<total;){stop.Token.ThrowIfCancellationRequested();int n=q.Read(l,r,17);
                    for(int i=0;i<n;i++)Check(l[i]==at+i && r[i]==-(at+i),"Cross-thread frame corruption");at+=n;if(n==0)Thread.Yield();
                }}catch{stop.Cancel();throw;}
            });
            Task.WaitAll(producer,consumer);Check(q.Count==0 && q.Dropped==0,"Final inventory");
        });
        test("clock tracks total capture plus wet inventory despite asynchronous DSP delivery",()=>{
            foreach(var scenario in new[]{(44100,48000,500.0),(48000,44100,-500.0),(48000,48000,0.0)}) {
                int inputRate=scenario.Item1,outputRate=scenario.Item2;double ppm=scenario.Item3;
                int outputPeriod=outputRate/100,capacity=(int)Math.Ceiling(outputRate*.022);
                var plan=DuplexBufferPlan.Create(inputRate,48000,outputRate,inputRate/100,outputPeriod,capacity,10);
                var source=new SpscAudioQueue(8192);var wet=new SpscAudioQueue(8192);var controls=new DspControls(AmpBypass:true);
                using var chain=new DspChain(null,null,48000,controls);var pipe=new AudioPipeline(source,chain,inputRate,48000,outputRate,plan.CaptureTargetFrames,controls);
                int chunk=(int)Math.Floor(128.0*outputRate/48000);var l=new float[chunk];var r=new float[chunk];
                var ioL=new float[capacity];var ioR=new float[capacity];bool started=false;int padding=0,empty=0;double captured=0,adjustment=0,error=0;long pushed=0;
                for(int ms=0;ms<60000;ms++) {
                    captured+=inputRate*(1+ppm/1e6)/1000.0;
                    if(ms%10==9){long count=(long)captured-pushed;for(int n=0;n<count;n++)Check(source.TryPush(.01f),"Capture overflow");pushed+=count;}
                    if(started && ms%10==9){if(padding<outputPeriod)empty++;padding=Math.Max(0,padding-outputPeriod);}
                    // A periodic 8 ms DSP delay must be absorbed by prepared audio, without
                    // changing device periods or deliberately discarding any guitar samples.
                    if(ms%250>=8){
                        int target=started?plan.WetTargetFrames:plan.InitialWetFrames;int budget=Math.Max(0,target-wet.Count),clockFrames=budget;bool updated=false;
                        while(budget>0){int count=Math.Min(chunk,budget);
                            if(!pipe.BeginRender(controls,count,started && !updated,clockFrames,clockErrorOverride:error))break;updated=true;
                            for(int n=0;n<count;n++)pipe.Read(out l[n],out r[n]);
                            adjustment=pipe.BufferedInputFrames+(wet.WritePosition+count)*(double)inputRate/outputRate-source.ReadPosition;
                            Check(wet.TryWrite(l,r,count),"Wet overflow");budget-=count;
                        }
                    }
                    if(!started && wet.Count>=plan.InitialWetFrames)started=true;
                    if(started)padding+=wet.Read(ioL,ioR,Math.Max(0,plan.RenderTargetFrames-padding));
                    double ratio=(double)inputRate/outputRate;
                    error=source.WritePosition-wet.ReadPosition*ratio+adjustment+padding*ratio-(plan.CaptureTargetFrames+plan.WetTargetFrames*ratio+plan.RenderTargetFrames*ratio);
                }
                Console.WriteLine($"  Duplex simulation {inputRate}->{outputRate}, imposed {ppm} ppm, tracked {pipe.DriftPpm:F1}, empty {empty}, source {source.Count}, wet {wet.Count}");
                Check(started && empty==0 && pipe.Underflows==0 && source.Dropped==0,"Delivery gap/underflow");
                Check(Math.Abs(pipe.DriftPpm-ppm)<180,"Clock saturated or failed to converge");
            }
        });
    }
}
