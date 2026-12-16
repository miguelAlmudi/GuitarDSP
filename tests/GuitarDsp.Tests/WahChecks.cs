using System.Text.Json;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Storage;

static class WahChecks
{
    private static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    private static void Near(double value,double target,double tolerance)=>Check(Math.Abs(value-target)<tolerance,$"{value} != {target}");
    private static float[] Run(float[] input,int rate,WahSettings settings,int block=128,bool pressed=true)
    {
        var p=new WahPedal(rate,settings);var result=new float[input.Length];var x=new float[block];
        for(int at=0;at<input.Length;at+=block){int n=Math.Min(block,input.Length-at);Array.Copy(input,at,x,0,n);p.Process(x,n,settings,pressed);Array.Copy(x,0,result,at,n);}return result;
    }
    public static void RunTests(Action<string,Action> test,string scratch)
    {
        test("Wah validation, legacy key migration and local preset persistence",()=>{
            foreach(var invalid in new[]{new WahSettings(HeelHz:float.NaN),new WahSettings(ToeHz:999),new WahSettings(Resonance:9),new WahSettings(RiseMs:0),new WahSettings(Mix:2)}){
                bool rejected=false;try{invalid.Validate();}catch(InvalidDataException){rejected=true;}Check(rejected,"Invalid wah accepted");
            }
            var legacy=JsonSerializer.Deserialize<PedalKeySettings>("{\"PitchKey\":\"W\",\"Toggle\":true}")!;
            legacy.Validate();Check(legacy.PitchKey=="W" && legacy.EffectiveWahKey=="F2","Legacy pitch key lost");
            bool collision=false;try{new PedalKeySettings("W",false,"W").Validate();}catch(InvalidDataException){collision=true;}Check(collision,"Key collision accepted");
            var oldTone=JsonSerializer.Deserialize<Tone>("{\"Pedals\":{\"Pitch\":{\"Enabled\":true,\"Semitones\":7}}}")!;
            Check(oldTone.Pedals?.Wah==null && oldTone.Pedals?.Pitch?.Semitones==7 && !oldTone.Controls.WahActive,"Legacy changed");
            var store=new LocalStore(Path.Combine(scratch,"wah-state"));
            File.WriteAllText(Path.Combine(store.Root,"state.json"),"{\"Version\":1,\"LastTone\":{\"GainDb\":8},\"Presets\":[{\"Name\":\"personal\",\"Tone\":{\"GainDb\":3}}],\"PedalKeys\":{\"PitchKey\":\"W\",\"Toggle\":true}}");
            var migrated=store.Load();Check(store.LoadWarning==null && migrated.LastTone.GainDb==8 && migrated.Presets[0].Name=="personal" && migrated.PedalKeys?.EffectiveWahKey=="F2","Legacy state reset");
            var tone=new Tone(Pedals:new(Wah:new(true,400,2500,6,120,300,.75f)));
            var state=new AppState{LastTone=tone,Presets=[new("wah",tone)],PedalKeys=new("Space",true,"F3",true)};
            store.Save(state);var loaded=store.Load();Check(loaded.LastTone==tone && loaded.Presets[0].Tone==tone && loaded.PedalKeys==state.PedalKeys,"Wah roundtrip");
            string json=File.ReadAllText(Path.Combine(store.Root,"state.json"));Check(!json.Contains("WahActive") && !json.Contains("PitchActive"),"Saved transient command");
        });
        test("Wah bypass, zero mix and release return exact dry without buffering",()=>{
            var input=Enumerable.Range(0,48000).Select(n=>(float)(.1*Math.Sin(n*.06))).ToArray();
            Check(Run(input,48000,new()).SequenceEqual(input),"Bypass changed input");
            Check(Run(input,48000,new(true,Mix:0)).SequenceEqual(input),"Mix zero changed input");
            Check(Run(input,48000,new(true),pressed:false).SequenceEqual(input),"Armed wah colored idle");
            var p=new WahPedal(48000);var x=Enumerable.Repeat(.1f,4800).ToArray();var s=new WahSettings(true,RiseMs:100,FallMs:100);
            p.Process(x,4800,s,true);p.Process(x,4800,s,false);p.Process(x,4800,s,false);
            Array.Fill(x,.1f);p.Process(x,4800,s,false);Check(x.All(v=>v==.1f),"Release not dry after fade");
            p.Process(x,4800,s,true);p.Process(x,4800,s with{Enabled=false},true);Array.Fill(x,.1f);p.Process(x,4800,new(),true);
            Check(x.All(v=>v==.1f),"Disabled wah stayed active");
        });
        test("Wah rise/fall positions follow sample counts and log sweep",()=>{
            foreach(int rate in new[]{44100,48000,96000}){
                var s=new WahSettings(true,RiseMs:100,FallMs:200);var p=new WahPedal(rate,s);var x=new float[rate];
                p.Process(x,rate/20,s,true);Near(p.CurrentPosition,.5,.0002);
                Near(p.CurrentFrequencyHz,Math.Sqrt(350*2200),7);
                p.Process(x,rate/20,s,true);Near(p.CurrentPosition,1,.00001);
                p.Process(x,rate/10,s,false);Near(p.CurrentPosition,.5,.0004);
                p.Process(x,rate/10,s,false);Near(p.CurrentPosition,0,.00001);
            }
        });
        test("Wah steady response matches independent bilinear bandpass oracle",()=>{
            foreach(int rate in new[]{44100,48000,96000})foreach(float q in new[]{1.5f,6})foreach(double hz in new[]{200.0,800,2200,4000}){
                var signal=Enumerable.Range(0,rate*2).Select(n=>(float)(.02*Math.Sin(2*Math.PI*hz*n/rate))).ToArray();
                var output=Run(signal,rate,new(true,Resonance:q,RiseMs:10),113);
                double inputPower=0,outputPower=0;for(int n=rate;n<rate*2;n++){inputPower+=signal[n]*signal[n];outputPower+=output[n]*output[n];}
                double ratio=Math.Tan(Math.PI*hz/rate)/Math.Tan(Math.PI*2200/rate);
                double expected=ratio*Math.Sqrt(1/q)/Math.Sqrt(Math.Pow(1-ratio*ratio,2)+Math.Pow(ratio/q,2));
                Near(Math.Sqrt(outputPower/inputPower),expected,.008);
            }
        });
        test("Wah block partition invariance and live extremes remain finite",()=>{
            var signal=Enumerable.Range(0,48000).Select(n=>(float)(.15*Math.Sin(n*.11))).ToArray();var settings=new WahSettings(true);
            Check(Run(signal,48000,settings,128).SequenceEqual(Run(signal,48000,settings,73)),"Partition changed sweep");
            foreach(int rate in new[]{8000,44100,48000,96000}){
                var p=new WahPedal(rate);var x=new float[128];
                for(int k=0;k<1600;k++){
                    for(int n=0;n<128;n++)x[n]=(float)(.5*Math.Sin((k*128+n)*.7));
                    p.Process(x,128,new(k%37<30,k%2==0?150:700,k%2==0?3500:1000,k%2==0?8:1,10,10,1),k%23<12);
                    Check(x.All(float.IsFinite) && x.Max(Math.Abs)<16 && p.CurrentPosition is >=0 and <=1,"Wah unstable");
                }
            }
        });
        test("Wah allocates no audio-loop memory and rejects DC / decays to silence",()=>{
            var p=new WahPedal(48000);var settings=new WahSettings(true,Resonance:8);var x=new float[128];
            for(int k=0;k<500;k++){Array.Fill(x,.1f);p.Process(x,128,settings,true);}
            Check(x.Max(Math.Abs)<.00001,"DC not rejected");
            for(int k=0;k<500;k++){Array.Clear(x);p.Process(x,128,settings,true);}
            Check(x.Max(Math.Abs)<.00001,"Silent tail did not decay");
            long start=GC.GetAllocatedBytesForCurrentThread();for(int k=0;k<1000;k++)p.Process(x,128,settings,k%30<15);
            Check(GC.GetAllocatedBytesForCurrentThread()-start==0,"Wah allocated");
        });
        test("Wah chain placement precedes nonlinear AMP against external-stage oracle",()=>{
            var settings=new WahSettings(true,Resonance:5,RiseMs:50,FallMs:70);
            var controls=new DspControls(GainDb:12,MasterDb:-24,Pedals:new(Wah:settings),WahActive:true);
            using var actual=new DspChain(null,null,48000,controls);using var reference=new DspChain(null,null,48000,controls with{Pedals=null,WahActive=false});
            var wah=new WahPedal(48000,settings);var x=new float[128];var pre=new float[128];var l=new float[128];var r=new float[128];var a=new float[128];var b=new float[128];
            for(int k=0;k<700;k++){
                for(int n=0;n<128;n++)x[n]=pre[n]=(float)(.08*Math.Sin((k*128+n)*.041));
                bool pressed=k%200<100;wah.Process(pre,128,settings,pressed);
                actual.Process(x,l,r,128,controls with{WahActive=pressed});reference.Process(pre,a,b,128,controls with{Pedals=null,WahActive=false});
                for(int n=0;n<128;n++){Near(l[n],a[n],.000001);Near(r[n],b[n],.000001);}
            }
            for(int k=0;k<400;k++)actual.Process(x,l,r,128,controls);
            long start=GC.GetAllocatedBytesForCurrentThread();for(int k=0;k<800;k++)actual.Process(x,l,r,128,controls);
            Check(GC.GetAllocatedBytesForCurrentThread()-start==0,"Wah chain allocated");
        });
        test("Pitch and wah have independent audio commands and can operate together",()=>{
            var outputs=new List<double>();
            foreach(bool pitch in new[]{false,true})foreach(bool wah in new[]{false,true}){
                var controls=new DspControls(MasterDb:-18,AmpBypass:true,Pedals:new(Pitch:new(true,12),Wah:new(true)),PitchActive:pitch,WahActive:wah);
                using var chain=new DspChain(null,null,48000,controls);var x=new float[128];var l=new float[128];var r=new float[128];var signal=new float[700*128];double power=0;
                for(int k=0;k<700;k++){for(int n=0;n<128;n++)x[n]=(float)(.1*Math.Sin(2*Math.PI*220*(k*128+n)/48000));chain.Process(x,l,r,128,controls);Array.Copy(l,0,signal,k*128,128);if(k>400)power+=l.Sum(v=>(double)v*v);}
                Check(l.All(float.IsFinite),"Combined effect nonfinite");outputs.Add(power);
                double hz=PedalChecks.PeakFrequency(signal,48000,48000),expected=pitch?440:220;
                Check(Math.Abs(1200*Math.Log2(hz/expected))<25,"Pitch command did not change frequency independently of wah");
            }
            Check(Math.Abs(outputs[0]-outputs[1])>.01 && Math.Abs(outputs[2]-outputs[3])>.01,"Wah command ignored with/without pitch");
        });
    }
}
