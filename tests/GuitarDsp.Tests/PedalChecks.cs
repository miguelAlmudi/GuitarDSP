using System.Text.Json;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Storage;
using NAudio.Dsp;
using NAudio.Wave;

static class PedalChecks
{
    private static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    private static void Near(double actual,double expected,double tolerance=1e-5)=>Check(Math.Abs(actual-expected)<tolerance,$"{actual} != {expected}");
    private static void Reject(Action action){try{action();}catch(InvalidDataException){return;}throw new Exception("Invalid pedal accepted");}
    public static void Run(Action<string,Action> test,string root,string scratch)
    {
        test("Pedal validation and legacy state migration / transient gesture excluded",()=>{
            Reject(()=>new PitchSettings(Semitones:float.NaN).Validate());Reject(()=>new PitchSettings(RiseMs:0).Validate());
            Reject(()=>new FilterSettings(Mode:(FilterMode)99).Validate());Reject(()=>new FilterSettings(Resonance:7).Validate());
            Reject(()=>new CompressorSettings(Ratio:0).Validate());Reject(()=>new ModulationSettings(PhaserFeedback:1).Validate());
            Reject(()=>new PedalKeySettings("Escape").Validate());
            var legacy=JsonSerializer.Deserialize<Tone>("{\"GainDb\":12}")!;
            Check(legacy.Pedals==null && !legacy.Controls.PitchActive,"Legacy behavior changed");
            var store=new LocalStore(Path.Combine(scratch,"pedals"));
            var pedals=new PedalSettings(new(true,-12,140,430,.8f),new(true,FilterMode.Vowel,600,3,1.5f,2,.6f,.7f),new(true,-20,4,2),new(true,.5f,.8f,.6f,.3f,true,4,.7f,1));
            var tone=new Tone(Pedals:pedals);var state=new AppState{LastTone=tone,PedalKeys=new("F8",true),Presets=[new("pedals",tone)]};
            store.Save(state);var loaded=store.Load();Check(loaded.LastTone==tone && loaded.Presets[0].Tone==tone && loaded.PedalKeys==state.PedalKeys,"Roundtrip");
            Check(!File.ReadAllText(Path.Combine(store.Root,"state.json")).Contains("PitchActive"),"Transient key saved");
        });
        test("Pitch disabled is sample exact; rise and return follow milliseconds",()=>{
            var pedal=new PitchPedal(48000);var input=Enumerable.Range(0,4800).Select(n=>(float)(.2*Math.Sin(n*.01))).ToArray();var output=new float[input.Length];
            pedal.Process(input,output,input.Length,new(),true);Check(input.SequenceEqual(output),"Disabled pitch added delay/color");
            var settings=new PitchSettings(true,12,100,200);
            pedal.Process(input,output,2400,settings,true);Near(pedal.CurrentSemitones,6,.001);
            pedal.Process(input,output,2400,settings,true);Near(pedal.CurrentSemitones,12,.001);
            pedal.Process(input,output,4800,settings,false);Near(pedal.CurrentSemitones,6,.002);
            pedal.Process(input,output,4800,settings,false);Near(pedal.CurrentSemitones,0,.001);
            pedal.Process(input,output,4800,settings,false);Check(input.AsSpan(1024).SequenceEqual(output.AsSpan(1024)),"Release did not return exact dry after crossfade");
        });
        test("Pitch spectrum reaches positive/negative intervals on low E and A4",()=>{
            foreach(int rate in new[]{44100,48000})foreach(double hz in new[]{82.4069,440.0})foreach(float shift in new[]{-12f,-5f,7f,12f}){
                var p=new PitchPedal(rate);var settings=new PitchSettings(true,shift,10,10);
                var input=Enumerable.Range(0,rate*2).Select(n=>(float)(.2*Math.Sin(2*Math.PI*hz*n/rate))).ToArray();var output=Pitch(p,input,settings,113);
                double expected=hz*Math.Pow(2,shift/12.0);double actual=PeakFrequency(output,rate,rate);
                Console.WriteLine($"  Pitch {rate} Hz: {hz:F2} / {shift:+0;-0} st -> {actual:F2} Hz (target {expected:F2})");
                Check(Math.Abs(1200*Math.Log2(actual/expected))<25,"Pitch target outside 25 cents");
                Check(output.All(float.IsFinite) && output.Max(Math.Abs)<1,"Pitch unstable");
            }
        });
        test("Pitch arbitrary block boundaries and parameter transitions remain finite",()=>{
            var signal=Enumerable.Range(0,24000).Select(n=>(float)(.2*Math.Sin(n*.13))).ToArray();var settings=new PitchSettings(true,-17,50,70);
            var a=Pitch(new(48000),signal,settings,128);var b=Pitch(new(48000),signal,settings,73);
            Check(a.SequenceEqual(b),"Block partition changed pitch");
            var p=new PitchPedal(48000);var output=new float[128];var x=new float[128];
            foreach(int rate in new[]{44100,48000,96000}){
                p=new(rate);
                for(int k=0;k<1600;k++){
                    for(int n=0;n<128;n++)x[n]=(float)(.2*Math.Sin((k*128+n)*.3));
                    p.Process(x,output,128,new(true,(k/20)%2==0?24:-24,10,10),k%60<40);
                    Check(output.All(float.IsFinite) && output.Max(Math.Abs)<2,"Pitch transition unstable");
                }
            }
        });
        test("Compressor static ratio and neutral bypass",()=>{
            var p=new PedalCompressor(48000);var x=Enumerable.Repeat(.5f,128).ToArray();p.Process(x,128,new());Check(x.All(v=>v==.5f),"Compressor bypass");
            for(int n=0;n<900;n++){Array.Fill(x,.5f);p.Process(x,128,new(true,-20,4,0));}
            Near(x[^1],Math.Pow(10,(-20+(20*Math.Log10(.5)+20)/4)/20),.0001);
        });
        test("Filter bank eight distinct modes / parameter extremes / silence",()=>{
            var energies=new List<double>();
            foreach(int rate in new[]{44100,48000,96000})foreach(var mode in Enum.GetValues<FilterMode>()){
                var s=new FilterSettings(true,mode);var f=new FilterLab(rate,s);var x=new float[128];double energy=0;
                for(int k=0;k<301+(int)Math.Ceiling(rate*1.5/128);k++){
                    for(int n=0;n<128;n++)x[n]=k>300?0:(float)(.15*Math.Sin(2*Math.PI*110*(k*128+n)/rate));
                    var set=k<200?s:s with{FrequencyHz=6000,Resonance=6,SpeedHz=8,Depth=1,Sensitivity=10};
                    f.Process(x,128,set);Check(x.All(float.IsFinite) && x.Max(Math.Abs)<4,"Filter unstable "+mode);
                    if(k is >50 and <150)energy+=x.Sum(v=>(double)v*v);
                }
                Check(x.Max(Math.Abs)<.002,"Filter/synth did not decay "+mode);
                if(rate==48000)energies.Add(energy);
            }
            Check(energies.DistinctBy(e=>Math.Round(e,2)).Count()==8,"Modes unexpectedly identical");
            var off=new FilterLab(48000,new());var dry=Enumerable.Repeat(.1f,128).ToArray();off.Process(dry,128,new());Check(dry.All(v=>v==.1f),"Filter bypass");
        });
        test("Filter live mode changes and effect toggles stay bounded",()=>{
            var f=new FilterLab(48000,new());var m=new StudioModulation(48000);var random=new Random(42);var l=new float[128];var r=new float[128];
            for(int k=0;k<1600;k++){
                for(int n=0;n<128;n++)l[n]=r[n]=(float)(random.NextDouble()*.4-.2);
                f.Process(l,128,new(k%25<20,(FilterMode)(k/10%8),k%2==0?100:6000,6,8,10,1,1));
                m.Process(l,r,128,new(k%25<20,8,1,1,.75f,k%17<12,12,1,1));
                Check(l.Concat(r).All(float.IsFinite) && l.Concat(r).Max(Math.Abs)<16,"Live switching unstable");
            }
        });
        test("Filter envelope responds to playing level",()=>{
            double Energy(float level){var s=new FilterSettings(true,FrequencyHz:250,Resonance:3,Sensitivity:1,Depth:1,Mix:1);var f=new FilterLab(48000,s);var x=new float[128];double sum=0;
                for(int k=0;k<400;k++){for(int n=0;n<128;n++)x[n]=level*(float)Math.Sin(2*Math.PI*700*(k*128+n)/48000);f.Process(x,128,s);if(k>100)sum+=x.Sum(v=>(double)v*v)/(level*level);}return sum;}
            Check(Math.Abs(Energy(.01f)-Energy(.2f))>100,"Envelope sensitivity inactive");
        });
        test("Phaser changes spectrum; tremolo stereo phase; neutral bypass",()=>{
            var m=new StudioModulation(48000);var l=Enumerable.Repeat(.2f,128).ToArray();var r=(float[])l.Clone();m.Process(l,r,128,new());Check(l.SequenceEqual(r) && l.All(x=>x==.2f),"Neutral modulation");
            var settings=new ModulationSettings(TremoloEnabled:true,TremoloRateHz:4,TremoloDepth:1,TremoloStereo:1);double separation=0;float min=1,max=0;
            for(int k=0;k<375;k++){Array.Fill(l,1);Array.Fill(r,1);m.Process(l,r,128,settings);if(k>40)for(int n=0;n<128;n++){min=Math.Min(min,l[n]);max=Math.Max(max,l[n]);separation+=Math.Abs(l[n]-r[n]);Near(l[n]+r[n],1,.00001);}}
            Check(min<.001 && max>.999 && separation>1000,"Tremolo modulation absent");
            m=new(48000);double change=0;
            for(int k=0;k<400;k++){for(int n=0;n<128;n++)l[n]=r[n]=(float)(.1*Math.Sin((k*128+n)*.08));var dry=(float[])l.Clone();m.Process(l,r,128,new(true,.5f,.8f,.5f,.3f));change+=l.Zip(dry).Sum(pair=>Math.Abs(pair.First-pair.Second));}
            Check(change>100,"Phaser absent");
        });
        test("Fixed final CAB processes all stereo effects, bypass and legacy settings",()=>{
            var path=Path.Combine(scratch,"post-stereo.wav");
            using(var wav=new WaveFileWriter(path,WaveFormat.CreateIeeeFloatWaveFormat(48000,2))){foreach(var pair in new[]{(.5f,.25f),(.1f,-.05f)}){wav.WriteSample(pair.Item1);wav.WriteSample(pair.Item2);}}
            var controls=new DspControls(AmpBypass:true,MasterDb:0,Effects:new(ChorusEnabled:true,DelayEnabled:true,DelayTimeMs:40,ReverbEnabled:true),Pedals:new(Modulation:new(TremoloEnabled:true,TremoloStereo:1)));
            // An obsolete false field cannot restore pre-FX routing.
            var node=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(new Tone(Effects:controls.Effects,Pedals:controls.Pedals)))!;
            node["Pedals"]!["CabAfterEffects"]=false;
            var legacyTone=JsonSerializer.Deserialize<Tone>(node.ToJsonString())!;
            Check(legacyTone.Pedals==controls.Pedals,"Legacy field lost pedal settings");
            Check(!JsonSerializer.Serialize(legacyTone).Contains("CabAfterEffects"),"Obsolete routing persisted");
            using var reference=new DspChain(null,null,48000,controls);
            using var actual=new DspChain(null,path,48000,controls with {Pedals=legacyTone.Pedals});
            var x=new float[128];var a=new float[128];var b=new float[128];var l=new float[128];var r=new float[128];
            for(int k=0;k<30;k++){reference.Process(x,a,b,128,controls);actual.Process(x,l,r,128,controls);}
            float prevL=0,prevR=0;double difference=0;
            for(int k=0;k<80;k++){
                controls=controls with {CabBypass=k%7==0};
                for(int n=0;n<128;n++)x[n]=(float)(.1*Math.Sin((k*128+n)*.07));reference.Process(x,a,b,128,controls);actual.Process(x,l,r,128,controls);
                for(int n=0;n<128;n++){Near(l[n],controls.CabBypass?a[n]:a[n]*.5f+prevL*.1f);Near(r[n],controls.CabBypass?b[n]:b[n]*.25f-prevR*.05f);prevL=a[n];prevR=b[n];difference+=Math.Abs(l[n]-r[n]);}
            }
            Check(difference>1,"Stereo collapsed");
        });
        test("New pedals bypass matches legacy pipeline reference and allocates no processing memory",()=>{
            var controls=new DspControls(AmpBypass:true,MasterDb:0);using var chain=new DspChain(null,null,48000,controls);
            var x=Enumerable.Repeat(.1f,128).ToArray();var l=new float[128];var r=new float[128];
            for(int k=0;k<100;k++)chain.Process(x,l,r,128,controls);
            foreach(float value in l)Near(value,.1,.000001);
            var active=controls with{Pedals=new(new(true,12,100,100),new(true),new(true),new(true,TremoloEnabled:true)),PitchActive=true};
            for(int k=0;k<500;k++)chain.Process(x,l,r,128,active);
            long start=GC.GetAllocatedBytesForCurrentThread();
            for(int k=0;k<1000;k++)chain.Process(x,l,r,128,active);
            long allocated=GC.GetAllocatedBytesForCurrentThread()-start;Check(allocated==0,"Audio loop allocated "+allocated);
        });
    }

    public static void Performance(Action<string,Action> test,string root)
    {
        test("all effects throughput (synthetic, not latency)",()=>{
            var rows=new List<string>{"scenario,avg_ms,p95_ms,p99_ms,max_ms,dsp_load_percent,allocated_bytes"};
            uint mode=NativeModel.BeginAudioThread();
            try {
                {
                    var controls=new DspControls(GainDb:18,MasterDb:-24,Effects:new(ChorusEnabled:true,DelayEnabled:true,ReverbEnabled:true),
                        Pedals:new(new(true,12),new(true,FilterMode.Vowel),new(true),new(true,TremoloEnabled:true),Wah:new(true)),PitchActive:true,WahActive:true);
                    using var chain=new DspChain(Path.Combine(root,"assets","factory","Models","Marshall JCM2000 crunch - Tim R.nam"),
                        Path.Combine(root,"assets","factory","IRs","Jester Brutal 4x12 - Blend 6.wav"),48000,controls);
                    var x=new float[128];var l=new float[128];var r=new float[128];
                    for(int n=0;n<128;n++)x[n]=(float)(.04*Math.Sin(n*.03));
                    for(int k=0;k<1000;k++)chain.Process(x,l,r,128,controls);
                    const int blocks=3750;var times=new double[blocks];long allocated=GC.GetAllocatedBytesForCurrentThread();
                    for(int k=0;k<blocks;k++){long started=System.Diagnostics.Stopwatch.GetTimestamp();chain.Process(x,l,r,128,controls);times[k]=System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;}
                    allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
                    Check(l.All(float.IsFinite) && r.All(float.IsFinite) && allocated==0,"Performance safety/allocation");
                    var sorted=times.Order().ToArray();double load=times.Sum()/(blocks*128.0/48000*1000)*100;
                    Console.WriteLine($"  Marshall + IR + all effects, CAB final: avg {times.Average():F4} ms, p95 {sorted[(int)(blocks*.95)]:F4}, p99 {sorted[(int)(blocks*.99)]:F4}, max {times.Max():F4}; load {load:F1}%; allocated {allocated}");
                    rows.Add(FormattableString.Invariant($"cab-final,{times.Average():F6},{sorted[(int)(blocks*.95)]:F6},{sorted[(int)(blocks*.99)]:F6},{times.Max():F6},{load:F3},{allocated}"));
                    Check(load<80,"Sustained DSP workload exceeds 80% budget on this machine");
                }
            } finally {NativeModel.EndAudioThread(mode);}
            File.WriteAllLines(Path.Combine(root,"validation","v0.10.1-pedal-cost.csv"),rows);
        });
    }
    private static float[] Pitch(PitchPedal p,float[] input,PitchSettings settings,int block)
    {
        var result=new float[input.Length];var x=new float[block];var y=new float[block];
        for(int offset=0;offset<input.Length;offset+=block){int n=Math.Min(block,input.Length-offset);Array.Copy(input,offset,x,0,n);p.Process(x,y,n,settings,true);Array.Copy(y,0,result,offset,n);}return result;
    }
    internal static double PeakFrequency(float[] signal,int offset,int rate)
    {
        const int size=32768;var fft=new Complex[size];
        for(int n=0;n<size;n++)fft[n].X=signal[offset+n]*(float)(.5-.5*Math.Cos(2*Math.PI*n/size));
        FastFourierTransform.FFT(true,15,fft);var mag=fft.Select(v=>(double)v.X*v.X+(double)v.Y*v.Y).ToArray();
        int peak=Enumerable.Range(15,size/2-16).MaxBy(n=>mag[n]);
        double a=Math.Log(Math.Max(mag[peak-1],1e-30)),b=Math.Log(Math.Max(mag[peak],1e-30)),c=Math.Log(Math.Max(mag[peak+1],1e-30));
        return (peak+.5*(a-c)/(a-2*b+c))*rate/size;
    }
}
