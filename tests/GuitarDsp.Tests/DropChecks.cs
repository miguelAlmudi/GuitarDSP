using System.Text.Json;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Storage;
using GuitarDsp.Core.Tuning;

static class DropChecks
{
    private static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    private static void Reject(Action action){try{action();}catch(InvalidDataException){return;}throw new Exception("Invalid setting accepted");}
    public static void Run(Action<string,Action> test,string scratch)
    {
        test("Drop and digital tuning migrate old state and persist without gestures",()=>{
            var old=JsonSerializer.Deserialize<Tone>("{\"Pedals\":{\"Pitch\":{\"Enabled\":true,\"Semitones\":12}}}")!;
            Check(old.Pedals!.Drop==null && old.Pedals.Tuning==null && !old.Controls.DropActive,"Legacy state enabled new effects");
            var tone=new Tone(Pedals:new(Drop:new(true,-12,140,350,.8f),Tuning:new(true,"drop-d","drop-c")));
            var keys=new PedalKeySettings("Space",false,"W",false,"F4",true);
            var store=new LocalStore(Path.Combine(scratch,"drop-tuning"));store.Save(new(){LastTone=tone,PedalKeys=keys,Presets=[new("Drop C",tone)]});
            var restored=store.Load();
            Check(restored.LastTone==tone && restored.Presets[0].Tone==tone && restored.PedalKeys==keys,"Roundtrip lost drop/tuning/keys");
            var json=File.ReadAllText(Path.Combine(store.Root,"state.json"));
            Check(!json.Contains("DropActive") && !json.Contains("EffectiveDropKey"),"Transient command persisted");
            foreach(var legacy in new[]{new PedalKeySettings(),new("D",true),new("W",false),new("Space",false,"D")}) {
                legacy.Validate();Check(legacy.EffectiveDropKey!=legacy.PitchKey && legacy.EffectiveDropKey!=legacy.EffectiveWahKey,"Key migration collision");
            }
            Reject(()=>new PedalKeySettings(DropKey:"Space").Validate());Reject(()=>new PedalKeySettings(DropKey:"Escape").Validate());
            Reject(()=>new PedalSettings(Drop:new(true,12)).Validate());
        });
        test("Digital tuning checks each string; standard is not Drop D or Drop C",()=>{
            Check(new DigitalTuningSettings(true,"standard","d-standard").Semitones==-2,"E to D standard");
            Check(new DigitalTuningSettings(true,"standard","c-standard").Semitones==-4,"E to C standard");
            Check(new DigitalTuningSettings(true,"drop-d","drop-c").Semitones==-2,"Drop D to Drop C");
            Check(new DigitalTuningSettings(true,"drop-c","drop-d").Semitones==2,"Drop C to Drop D");
            Reject(()=>new DigitalTuningSettings(true,"standard","drop-d").Validate());
            Reject(()=>new DigitalTuningSettings(false,"standard","drop-c").Validate());
            Reject(()=>new DigitalTuningSettings(true,"chromatic","standard").Validate());
            Reject(()=>new DigitalTuningSettings(true,"standard","unknown").Validate());
            foreach(var source in DigitalTuningCatalog.Sources)foreach(var target in DigitalTuningCatalog.Sources) {
                bool expected=source.Notes.Count==target.Notes.Count && target.Notes.Zip(source.Notes,(a,b)=>a-b).Distinct().Count()==1;
                Check(DigitalTuningCatalog.TryInterval(source,target,out _)==expected,"Compatibility mismatch "+source.Id+" / "+target.Id);
            }
        });
        test("Digital tuning and separate drop reach low-string target frequencies through actual chain",()=>{
            foreach(int rate in new[]{44100,48000})foreach(var scenario in new[]{
                (new PedalSettings(Tuning:new(true,"standard","d-standard")),false,82.4069,-2),
                (new PedalSettings(Tuning:new(true,"standard","c-standard")),false,82.4069,-4),
                (new PedalSettings(Tuning:new(true,"drop-d","drop-c")),false,73.4162,-2),
                (new PedalSettings(Drop:new(true,-12,10,10)),true,82.4069,-12)}) {
                var controls=new DspControls(MasterDb:0,AmpBypass:true,Pedals:scenario.Item1,DropActive:scenario.Item2);
                var output=Render(rate,controls,scenario.Item3,113);
                double actual=PedalChecks.PeakFrequency(output,rate,rate),expected=scenario.Item3*Math.Pow(2,scenario.Item4/12.0);
                Check(Math.Abs(1200*Math.Log2(actual/expected))<25,$"{rate}: {actual} vs {expected}");
            }
        });
        test("Drop and up keep independent ramps in one shared graph; latency follows wet tails",()=>{
            var pedals=new PedalSettings(Pitch:new(true,12,10,10),Drop:new(true,-12,10,10),Tuning:new(true));
            var controls=new DspControls(AmpBypass:true,MasterDb:0,Pedals:pedals,PitchActive:true,DropActive:true);
            using var chain=new DspChain(null,null,48000,controls);var x=new float[128];var l=new float[128];var r=new float[128];
            for(int k=0;k<500;k++)chain.Process(x,l,r,128,controls);
            Check(chain.PitchWindowSamples==PitchRack.ReportedBufferingSamples(48000,true),"Combined pitches did not share latency");
            controls=controls with{DropActive=false};for(int k=0;k<100;k++)chain.Process(x,l,r,128,controls);
            Check(chain.PitchWindowSamples==PitchRack.ReportedBufferingSamples(48000,true),"Releasing drop changed shared latency");
            controls=controls with{PitchActive=false,Pedals=pedals with{Tuning=new(false)}};
            for(int k=0;k<100;k++)chain.Process(x,l,r,128,controls);
            Check(chain.PitchWindowSamples==0,"Bypass/return retained window count");
            var both=Render(48000,new(AmpBypass:true,MasterDb:0,Pedals:pedals with{Tuning=null},PitchActive:true,DropActive:true),440,128);
            Check(Math.Abs(PedalChecks.PeakFrequency(both,48000,48000)-440)<3,"Serial +12 and -12 did not cancel interval");
        });
        test("All fourteen modules count correctly and allocate zero audio-loop memory",()=>{
            var controls=new DspControls(Effects:new(ChorusEnabled:true,DelayEnabled:true,ReverbEnabled:true),Gate:new(true),
                Pedals:new(new(true),new(true),new(true),new(true,TremoloEnabled:true),new(true),new(true,-12),new(true)),PitchActive:true,WahActive:true,DropActive:true);
            Check(DspActivity.CountEnabled(controls,true)==14,"Module count");
            Check(DspActivity.CountEnabled(controls,false)==13,"Absent cabinet counted");
            Check(DspActivity.CountEnabled(new(AmpBypass:true,CabBypass:true),true)==0,"Bypassed modules counted");
            using var chain=new DspChain(null,null,48000,controls);var x=new float[128];var l=new float[128];var r=new float[128];
            for(int k=0;k<500;k++)chain.Process(x,l,r,128,controls);
            long start=GC.GetAllocatedBytesForCurrentThread();for(int k=0;k<1000;k++)chain.Process(x,l,r,128,controls);
            Check(GC.GetAllocatedBytesForCurrentThread()==start,"Audio loop allocates");Check(chain.ActiveEffects==13,"Runtime counter mismatch");
            var changing=new[]{controls,controls with{Pedals=controls.Pedals! with{Tuning=new(true,"drop-d","drop-c")}},controls with{Pedals=controls.Pedals! with{Tuning=new(false)}}};
            for(int k=0;k<100;k++)chain.Process(x,l,r,128,changing[k%changing.Length]);
            start=GC.GetAllocatedBytesForCurrentThread();for(int k=0;k<1000;k++)chain.Process(x,l,r,128,changing[k%changing.Length]);
            Check(GC.GetAllocatedBytesForCurrentThread()==start,"Control changes allocate in audio worker");
        });
        test("DSP processing meter updates during real pipeline reads",()=>{
            var controls=new DspControls(AmpBypass:true,Pedals:new(Tuning:new(true)));
            using var chain=new DspChain(null,null,48000,controls);var q=new MonoQueue(48000);
            for(int n=0;n<24000;n++)q.Push((float)(.1*Math.Sin(n*.03)));
            var pipeline=new AudioPipeline(q,chain,48000,48000,48000,512,controls);
            Check(pipeline.BeginRender(controls,128),"Pipeline not primed");for(int n=0;n<12000;n++)pipeline.Read(out _,out _);
            Check(pipeline.RecentDspMs>0 && double.IsFinite(pipeline.RecentDspMs) && pipeline.WorstDspMs>=pipeline.RecentDspMs,"Processing meter invalid");
            Check(chain.PitchWindowSamples==PitchRack.ReportedBufferingSamples(48000,true) && pipeline.Underflows==0,"Window/capture telemetry mismatch");
        });
        test("Digital tuning transposes a simultaneous chord and is invariant to partial blocks",()=>{
            const int rate=48000;double[] notes=[82.4069,110,138.5913];
            var controls=new DspControls(AmpBypass:true,MasterDb:0,Pedals:new(Tuning:new(true)));
            float[] Chord(int block) {
                using var chain=new DspChain(null,null,rate,controls);var x=new float[128];var l=new float[128];var r=new float[128];var result=new float[rate*2];
                for(int at=0;at<result.Length;at+=block){int n=Math.Min(block,result.Length-at);
                    for(int i=0;i<n;i++){x[i]=0;foreach(double hz in notes)x[i]+=(float)(.06*Math.Sin(2*Math.PI*hz*(at+i)/rate));}
                    chain.Process(x,l,r,n,controls);Array.Copy(l,0,result,at,n);
                }return result;
            }
            var a=Chord(128);var b=Chord(73);Check(a.SequenceEqual(b),"Partial DSP blocks changed transposition");
            const int size=32768;var fft=new NAudio.Dsp.Complex[size];
            for(int i=0;i<size;i++)fft[i].X=a[rate+i]*(float)(.5-.5*Math.Cos(2*Math.PI*i/size));
            NAudio.Dsp.FastFourierTransform.FFT(true,15,fft);
            var mag=fft.Select(v=>(double)v.X*v.X+(double)v.Y*v.Y).ToArray();
            foreach(double hz in notes) {
                double expected=hz*Math.Pow(2,-2/12.0);int bin=(int)Math.Round(expected*size/rate);
                int peak=Enumerable.Range(bin-3,7).MaxBy(k=>mag[k]);
                double x=Math.Log(Math.Max(1e-30,mag[peak-1])),y=Math.Log(Math.Max(1e-30,mag[peak])),z=Math.Log(Math.Max(1e-30,mag[peak+1]));
                double actual=(peak+.5*(x-z)/(x-2*y+z))*rate/size;
                Console.WriteLine($"  Chord {hz:F2} -> target {expected:F2}; peak {actual:F2}; error {1200*Math.Log2(actual/expected):F1} cents; power {mag[peak]:E3}");
                Check(mag[peak]>1e-7 && Math.Abs(1200*Math.Log2(actual/expected))<35,"Chord component missing or shifted incorrectly");
            }
        });
    }
    private static float[] Render(int rate,DspControls controls,double hz,int block)
    {
        using var chain=new DspChain(null,null,rate,controls);var x=new float[128];var l=new float[128];var r=new float[128];var result=new float[rate*2];
        for(int at=0;at<result.Length;at+=block){int n=Math.Min(block,result.Length-at);for(int i=0;i<n;i++)x[i]=(float)(.12*Math.Sin(2*Math.PI*hz*(at+i)/rate));chain.Process(x,l,r,n,controls);Array.Copy(l,0,result,at,n);}
        Check(result.All(float.IsFinite) && result.Max(Math.Abs)<.98f,"Non-finite or clipped output");return result;
    }
    public static void Performance(Action<string,Action> test,string root)
    {
        test("Drop/tuning cost by scenario (offline, not physical latency)",()=>{
            var rows=new List<string>{"scenario,avg_ms,p99_ms,max_ms,dsp_load_percent,pitch_buffering_samples,allocated_bytes"};
            var baseline=new DspControls(GainDb:18,MasterDb:-24);
            var scenarios=new Dictionary<string,DspControls>{
                ["amp-cab"]=baseline,
                ["pitch-up"]=baseline with{Pedals=new(Pitch:new(true)),PitchActive=true},
                ["pitch-drop"]=baseline with{Pedals=new(Drop:new(true,-12)),DropActive=true},
                ["digital-tuning"]=baseline with{Pedals=new(Tuning:new(true))},
                ["three-pitch-stages"]=baseline with{Pedals=new(Pitch:new(true),Drop:new(true,-12),Tuning:new(true)),PitchActive=true,DropActive=true},
                ["all-effects"]=baseline with{Effects=new(ChorusEnabled:true,DelayEnabled:true,ReverbEnabled:true),Gate=new(true),
                    Pedals=new(new(true),new(true),new(true),new(true,TremoloEnabled:true),new(true),new(true,-12),new(true)),PitchActive=true,DropActive=true,WahActive=true}
            };
            var full=scenarios["all-effects"];scenarios["all-effects-partial"]=full with{Pedals=full.Pedals! with{Pitch=full.Pedals!.Pitch! with{Mix=.5f},Drop=full.Pedals!.Drop! with{Mix=.5f}}};
            scenarios["digital-tuning-fast"]=baseline with{Pedals=new(Tuning:new(true,Response:DigitalTuningResponse.Fast))};
            var partial=scenarios["all-effects-partial"];scenarios["all-effects-partial-fast"]=partial with{Pedals=partial.Pedals! with{Tuning=new(true,Response:DigitalTuningResponse.Fast)}};
            uint mode=NativeModel.BeginAudioThread();
            try {foreach(var (name,controls) in scenarios) {
                using var chain=new DspChain(Path.Combine(root,"assets","factory","Models","Marshall JCM2000 crunch - Tim R.nam"),
                    Path.Combine(root,"assets","factory","IRs","Jester Brutal 4x12 - Blend 6.wav"),48000,controls);
                var x=new float[128];var l=new float[128];var r=new float[128];for(int n=0;n<128;n++)x[n]=(float)(.04*Math.Sin(n*.03));
                for(int k=0;k<1000;k++)chain.Process(x,l,r,128,controls);
                const int blocks=3750;var times=new double[blocks];long allocated=GC.GetAllocatedBytesForCurrentThread();
                for(int k=0;k<blocks;k++){long start=System.Diagnostics.Stopwatch.GetTimestamp();chain.Process(x,l,r,128,controls);times[k]=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;}
                allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;Check(allocated==0,"Performance loop allocated");
                var sorted=times.Order().ToArray();double load=times.Average()/(128.0/48)*100;
                rows.Add(FormattableString.Invariant($"{name},{times.Average():F6},{sorted[(int)(blocks*.99)]:F6},{times.Max():F6},{load:F3},{chain.PitchWindowSamples},{allocated}"));
                Console.WriteLine($"  {name}: avg {times.Average():F4} ms, p99 {sorted[(int)(blocks*.99)]:F4}, max {times.Max():F4}; budget {load:F1}%; windows {chain.PitchWindowSamples}; allocated {allocated}");
                Check(load<85 && l.All(float.IsFinite) && r.All(float.IsFinite),"Sustained workload exceeds budget or invalid audio");
            }} finally {NativeModel.EndAudioThread(mode);}
            File.WriteAllLines(Path.Combine(root,"validation","v0.13.1-pitch-cost.csv"),rows);
        });
    }
}
