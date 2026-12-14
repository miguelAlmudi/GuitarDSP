using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;

internal static class BufferChecks
{
    private static void Check(bool valid,string message) { if(!valid)throw new Exception(message); }
    public static void Register(Action<string,Action> test,string root)
    {
        test("Buffer plans preserve reserve and distinguish period from capacity",()=>{
            foreach(int reserve in new[]{0,10,20,40,80}) {
                var plan=AudioBufferPlan.Create(48000,48000,48000,480,480,1056,reserve);
                Check(plan.CaptureTargetFrames==672+reserve*48,"Capture margin/reserve");
                Check(plan.RenderTargetFrames==1056,"Coarse driver must retain its full protection");
            }
            foreach(var rates in new[]{(44100,48000),(48000,44100),(8000,192000),(192000,8000)}) {
                var plan=AudioBufferPlan.Create(rates.Item1,48000,rates.Item2,rates.Item1/100,rates.Item2/100,rates.Item2/50,10);
                Check(plan.CaptureTargetFrames>=rates.Item1/100+rates.Item1/100,"Reserve lost on conversion");
                Check(plan.RenderTargetFrames<=rates.Item2/50 && plan.RenderTargetFrames>=rates.Item2/100,"Capacity bound");
            }
            Check(AudioBufferPlan.Create(48000,48000,48000,48,48,64,10).RenderTargetFrames==64,"Tiny driver buffer");
            Check(AudioBufferPlan.Create(48000,48000,48000,480,480,4800,0).RenderTargetFrames==1056,"Large capacity should not become latency target");
        });
        test("Buffer FIR pull prediction covers phase changes, drift and partial blocks",()=>{
            foreach(var rates in new[]{(44100,48000),(48000,44100),(48000,48000),(8000,192000),(192000,8000)})
            foreach(bool adaptive in new[]{false,true}) {
                int consumed=0;
                var converter=new StreamingResampler(rates.Item1,rates.Item2,(out float l,out float r)=>{consumed++;l=.1f;r=-.1f;},adaptive);
                for(int k=0;k<32;k++) {
                    converter.SetClockCorrection(k%3==0?-.002:k%3==1?.002:0);
                    int count=new[]{1,127,128,479,480,1056}[k%6];
                    int needed=converter.RequiredSourceFrames(count),before=consumed;
                    Check(converter.RequiredSourceFrames(0)==0 && consumed==before,"Prediction mutated converter");
                    for(int n=0;n<count;n++)converter.Read(out _,out _);
                    int actual=consumed-before;
                    Check(needed>=actual && needed<=actual+1,$"Prediction {rates} adaptive={adaptive}: {needed}/{actual}");
                }
            }
        });
        test("Buffer pipeline waits for capture without consuming silence and resumes continuously",()=>{
            var controls=new DspControls(AmpBypass:true,MasterDb:0);
            foreach(var rates in new[]{(48000,48000),(44100,48000),(48000,44100)}) {
                using var chain=new DspChain(null,null,48000,controls);
                var q=new MonoQueue(8192);var pipeline=new AudioPipeline(q,chain,rates.Item1,48000,rates.Item2,128,controls);
                Check(!pipeline.BeginRender(controls,480) && !pipeline.Primed,"Empty capture primed");
                for(int n=0;n<2048;n++)q.Push(.1f);
                Check(pipeline.BeginRender(controls,480),"Initial readiness");
                for(int n=0;n<480;n++)pipeline.Read(out _,out _);
                while(q.TryPop(out _)){}
                double correction=pipeline.DriftPpm;
                for(int n=0;n<10;n++)Check(!pipeline.BeginRender(controls,480),"Starved pull must be deferred");
                Check(pipeline.Primed && q.Count==0 && pipeline.Underflows==0 && pipeline.DriftPpm==correction,"Deferred read changed audio/clock state");
                for(int n=0;n<2048;n++)q.Push(.1f);
                Check(pipeline.BeginRender(controls,480),"Resume readiness");
                for(int n=0;n<480;n++)pipeline.Read(out _,out _);
                Check(pipeline.Underflows==0,"Read prediction did not cover converters/block rounding");
            }
        });
        test("Buffer clock tracking and audio are invariant when one service is split into small packets",()=>{
            var controls=new DspControls(AmpBypass:true,MasterDb:0);
            foreach(var rates in new[]{(48000,48000),(44100,48000),(48000,44100)}) {
                using var chainA=new DspChain(null,null,48000,controls);using var chainB=new DspChain(null,null,48000,controls);
                var qa=new MonoQueue(16384);var qb=new MonoQueue(16384);
                for(int n=0;n<4096;n++){qa.Push(.05f);qb.Push(.05f);}
                var a=new AudioPipeline(qa,chainA,rates.Item1,48000,rates.Item2,1152,controls);
                var b=new AudioPipeline(qb,chainB,rates.Item1,48000,rates.Item2,1152,controls);
                int frames=rates.Item2/100,packet=Math.Max(1,(int)Math.Floor(128.0*rates.Item2/48000));var reference=new float[frames];
                for(int tick=0;tick<600;tick++) {
                    for(int n=0;n<rates.Item1/100;n++){float value=(float)(.05*Math.Sin((tick*rates.Item1/100+n)*.1));qa.Push(value);qb.Push(value);}
                    Check(a.BeginRender(controls,frames),"Reference readiness");for(int n=0;n<frames;n++)a.Read(out reference[n],out _);
                    for(int offset=0;offset<frames;offset+=packet){
                        int count=Math.Min(packet,frames-offset);
                        Check(b.BeginRender(controls,count,offset==0,frames),"Packet readiness");
                        for(int n=0;n<count;n++){b.Read(out float actual,out _);Check(Math.Abs(actual-reference[offset+n])<1e-6,"Packet boundary changed audio");}
                    }
                    Check(a.DriftPpm==b.DriftPpm,"Packet boundary changed clock controller");
                }
                Check(a.Underflows==0 && b.Underflows==0 && qa.Dropped==0 && qb.Dropped==0,"Packet starvation/overflow");
            }
        });
        test("Buffer protection grows for slow work and late wakes without shrinking or exceeding capacity",()=>{
            var guard=new RenderQueueGuard(48000,480,1056,720);
            Check(guard.FramesToWrite(576)==144 && guard.FramesToWrite(900)==0,"Overfilled target");
            guard.ObserveWork(5);Check(guard.TargetFrames==888,"Processing protection");
            guard.ObserveWork(.1);guard.ObserveServiceGap(5);Check(guard.TargetFrames==888,"Protection shrank");
            guard.ObserveServiceGap(11);Check(guard.TargetFrames==1008,"Late wake protection");
            guard.ObserveStarvation();Check(guard.TargetFrames==1056,"Fallback capacity");
            long allocated=GC.GetAllocatedBytesForCurrentThread();
            for(int n=0;n<10000;n++){guard.ObserveWork(3);guard.ObserveServiceGap(5);guard.FramesToWrite(480);}
            Check(GC.GetAllocatedBytesForCurrentThread()==allocated,"Protection allocated on audio thread");
        });
        test("Buffer simulation reduces matched-clock delay and preserves jitter/drift continuity",()=>{
            var rows=new List<string>{"input_rate,output_rate,reserve_ms,capture_phase_ms,capture_delay_ms,drift_ppm,legacy_impulse_ms,new_impulse_ms,improvement_ms,new_missing_input,new_missing_output,new_dropped"};
            foreach(var scenario in new[]{(48000,48000,0,0,0,0.0),(48000,48000,10,3,10,0.0),
                (48000,48000,20,3,20,0.0),(44100,48000,10,3,10,.001),(48000,44100,20,0,20,-.001)}) {
                var old=Simulate(false,scenario.Item1,scenario.Item2,scenario.Item3,scenario.Item4,scenario.Item5,scenario.Item6);
                var current=Simulate(true,scenario.Item1,scenario.Item2,scenario.Item3,scenario.Item4,scenario.Item5,scenario.Item6);
                double improvement=old.ImpulseMs-current.ImpulseMs;
                Console.WriteLine($"  Queue {scenario}: impulse old/new {old.ImpulseMs:F3}/{current.ImpulseMs:F3} ms; improvement {improvement:F3}; missing IN/OUT {current.MissingInput}/{current.MissingOutput}; dropped {current.Dropped}");
                Check(current.MissingInput==0 && current.MissingOutput==0 && current.Dropped==0,"Reduced queues regressed continuity");
                if(scenario.Item6==0)Check(improvement>1,"No meaningful matched-clock queue-delay reduction");
                else Check(current.ImpulseMs<100,"Excessive queue delay under independent clocks");
                rows.Add(FormattableString.Invariant($"{scenario.Item1},{scenario.Item2},{scenario.Item3},{scenario.Item4},{scenario.Item5},{scenario.Item6*1e6:F0},{old.ImpulseMs:F6},{current.ImpulseMs:F6},{improvement:F6},{current.MissingInput},{current.MissingOutput},{current.Dropped}"));
            }
            File.WriteAllLines(Path.Combine(root,"validation","v0.10.1-queue-simulation.csv"),rows);
        });
    }

    private sealed record Result(double ImpulseMs,long MissingInput,int MissingOutput,long Dropped);
    private static Result Simulate(bool optimized,int inputRate,int outputRate,int reserve,int capturePhase,int delayMs,double drift)
    {
        int inputPeriod=inputRate/100,outputPeriod=outputRate/100,capacity=(int)Math.Ceiling(outputRate*.022);
        var plan=AudioBufferPlan.Create(inputRate,48000,outputRate,inputPeriod,outputPeriod,capacity,reserve);
        int target=optimized?plan.CaptureTargetFrames:inputPeriod+(int)Math.Ceiling(256.0*inputRate/48000)+128+reserve*inputRate/1000;
        var controls=new DspControls(AmpBypass:true,MasterDb:0);
        using var chain=new DspChain(null,null,48000,controls);
        var q=new MonoQueue(Math.Max(4096,target*8));
        var pipe=optimized?new AudioPipeline(q,chain,inputRate,48000,outputRate,target,controls):null;
        var legacy=optimized?null:new LegacyAudioPipeline(q,chain,inputRate,48000,outputRate,target,controls);
        var output=new Queue<float>(capacity);
        var guard=new RenderQueueGuard(outputRate,outputPeriod,capacity,optimized?plan.RenderTargetFrames:capacity);
        int pending=0,inputAt=0,missingOutput=0;
        double captureRemainder=0,peakTime=-1;float peak=0;
        bool audioStarted=false;
        for(int ms=0;ms<11000;ms++) {
            bool renderTick=ms%10==0,captureTick=ms>=capturePhase && (ms-capturePhase)%10==0;
            if(renderTick)for(int n=0;n<outputPeriod;n++) {
                if(output.TryDequeue(out float value)) {
                    if(Math.Abs(value)>peak){peak=Math.Abs(value);peakTime=ms+1000.0*n/outputRate;}
                } else if(ms>500)missingOutput++;
            }
            if(captureTick){captureRemainder+=inputPeriod*(1+drift);int frames=(int)captureRemainder;captureRemainder-=frames;pending+=frames;}
            if(ms%5!=0 && !captureTick && !renderTick)continue;
            if(ms<4000 || ms>=4000+delayMs) {
                for(int n=0;n<pending;n++){q.Push(inputAt==inputRate*8?.4f:0);inputAt++;}pending=0;
            }
            int budget=optimized && !audioStarted?capacity-output.Count:guard.FramesToWrite(output.Count);
            int clockFrames=budget; bool clockUpdated=false;
            while(budget>0) {
                int available=budget;
                if(optimized)available=Math.Min(available,Math.Min(outputPeriod,Math.Max(1,(int)Math.Floor(128.0*outputRate/48000))));
                bool ready;
                if(optimized)ready=pipe!.BeginRender(controls,available,!clockUpdated,clockFrames);
                else{legacy!.BeginRender(controls,available);ready=legacy.Primed;}
                if(optimized && pipe!.Primed && !ready)break;
                if(ready)clockUpdated=true;
                for(int n=0;n<available;n++){
                    float l;
                    if(optimized)pipe!.Read(out l,out _);else legacy!.Read(out l,out _);
                    output.Enqueue(l);
                }
                if(ready)audioStarted=true;
                budget-=available;
            }
        }
        Check(peak>.1f && peakTime>8000,"Impulse did not reach output");
        return new(peakTime-8000,pipe?.Underflows ?? legacy!.Underflows,missingOutput,q.Dropped);
    }
}
