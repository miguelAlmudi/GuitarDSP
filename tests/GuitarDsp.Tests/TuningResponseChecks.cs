using System.Text.Json;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Storage;
using NAudio.Dsp;

static class TuningResponseChecks
{
    private static void Check(bool value,string message){if(!value)throw new Exception(message);}
    public static void Run(Action<string,Action> test,string scratch)
    {
        test("Tuning response preserves legacy quality and persists explicit fast presets",()=>{
            var legacy=JsonSerializer.Deserialize<DigitalTuningSettings>("{\"Enabled\":true,\"SourceId\":\"standard\",\"TargetId\":\"c-standard\"}")!;
            Check(legacy.Response==DigitalTuningResponse.Quality && legacy.Semitones==-4,"Legacy mode changed");
            var tone=new Tone(Pedals:new(Tuning:legacy with{Response=DigitalTuningResponse.Fast}));
            var store=new LocalStore(Path.Combine(scratch,"fast-response"));store.Save(new(){LastTone=tone,Presets=[new("Fast C",tone)]});
            Check(store.Load().LastTone==tone && store.Load().Presets[0].Tone==tone,"Fast response lost on disk");
            bool rejected=false;try{(legacy with{Response=(DigitalTuningResponse)99}).Validate();}catch(InvalidDataException){rejected=true;}
            Check(rejected,"Invalid response accepted");
        });
        test("Tuning native response delay is exact at every supported rate",()=>{
            foreach(int rate in new[]{8000,44100,48000,96000,192000})foreach(bool fast in new[]{false,true}){
                using var pitch=NativePitch.Open(PitchRack.AnalysisSamples(rate,true),PitchRack.SynthesisSamples(rate),fast);
                var x=new float[128];var y=new float[128];int impulse=4096,peak=-1;float maximum=0;
                for(int at=0;at<20000;at+=128){Array.Clear(x);if(impulse>=at && impulse<at+128)x[impulse-at]=.2f;pitch.Process(x,y,128,0);
                    for(int n=0;n<128;n++)if(Math.Abs(y[n])>maximum){maximum=Math.Abs(y[n]);peak=at+n;}}
                Check(peak-impulse==pitch.LatencySamples && Math.Abs(maximum-.2)<1e-6,"Native delay mismatch");
                Check(pitch.LatencySamples+PitchRack.Quantum==PitchRack.ReportedBufferingSamples(rate,true,fast),"Displayed delay mismatch");
            }
        });
        test("Tuning fast response keeps low-note and simultaneous chord frequencies with arbitrary blocks",()=>{
            foreach(int rate in new[]{44100,48000})foreach(int shift in new[]{-1,-2,-4})foreach(bool chord in new[]{false,true}){
                double[] notes=chord?[82.4069,110,138.5913]:[82.4069];var signal=new float[rate*2];
                for(int n=0;n<signal.Length;n++)for(int j=0;j<notes.Length;j++)signal[n]+=(float)(.04*Math.Sin(2*Math.PI*notes[j]*n/rate+.3*j));
                var fast=Render(signal,rate,shift,true,128);var partial=Render(signal,rate,shift,true,73);
                Check(fast.SequenceEqual(partial),"Partition changed fast response");
                const int size=32768;var fft=new Complex[size];for(int n=0;n<size;n++)fft[n].X=fast[rate+n]*(float)(.5-.5*Math.Cos(2*Math.PI*n/size));FastFourierTransform.FFT(true,15,fft);
                var power=fft.Select(v=>(double)v.X*v.X+(double)v.Y*v.Y).ToArray();double worst=0;
                foreach(double hz in notes){double expected=hz*Math.Pow(2,shift/12.0);int bin=(int)Math.Round(expected*size/rate),peak=Enumerable.Range(bin-4,9).MaxBy(k=>power[k]);
                    double a=Math.Log(Math.Max(1e-30,power[peak-1])),b=Math.Log(Math.Max(1e-30,power[peak])),c=Math.Log(Math.Max(1e-30,power[peak+1]));double actual=(peak+.5*(a-c)/(a-2*b+c))*rate/size;
                    worst=Math.Max(worst,Math.Abs(1200*Math.Log2(actual/expected)));Check(power[peak]>1e-7 && worst<15,"Low note/chord mistuned");}
                Console.WriteLine($"  Fast response {rate} Hz, {shift} st, {(chord?"chord":"single")}: worst {worst:F2} cents");
            }
        });
        test("Tuning fast response reduces synthetic attack delay without excessive transient gain",()=>{
            const int rate=48000;foreach(double hz in new[]{82.4069,440.0})foreach(int shift in new[]{-2,-4}){
                var signal=new float[rate*2];for(int n=0;n<signal.Length;n++)signal[n]=(float)(.12*Math.Exp(-.5*Math.Pow((n-rate)/240.0,2))*Math.Sin(2*Math.PI*hz*n/rate));
                var quality=Render(signal,rate,shift,false,128);var fast=Render(signal,rate,shift,true,128);
                int source=Envelope(signal),before=Envelope(quality)-source,after=Envelope(fast)-source;
                Console.WriteLine($"  Fast attack {hz:F2} Hz, {shift} st: quality {before/48.0:F2} ms; fast {after/48.0:F2} ms (software RMS criterion)");
                Check(after>=0 && after<before-800,"Fast response failed to reduce attack delay");
                Check(fast.Max(Math.Abs)<.24 && fast.Max(Math.Abs)>.025,"Unbounded or missing transient");
            }
        });
        test("Tuning fast shared rack keeps transitions finite and performs no hot managed allocations",()=>{
            foreach(int rate in new[]{8000,44100,48000,96000,192000}){
                using var rack=new PitchRack(rate,true);var x=new float[128];var y=new float[128];
                var up=new PitchSettings(true,12,10,10,.5f);var down=new PitchSettings(true,-12,10,10,.5f);
                for(int k=0;k<300;k++){for(int n=0;n<128;n++)x[n]=(float)(.03*Math.Sin((k*128+n)*.017));rack.Process(x,y,128,up,down,k%3!=0,-4,k%5<3,k%7<4);Check(y.All(float.IsFinite) && y.Max(Math.Abs)<1,"Fast transition unstable");}
                long allocated=GC.GetAllocatedBytesForCurrentThread();for(int k=0;k<500;k++)rack.Process(x,y,128,up,down,true,-4,true,true);
                Check(GC.GetAllocatedBytesForCurrentThread()==allocated,"Fast processing allocated managed memory");
                Check(rack.BufferingSamples==PitchRack.ReportedBufferingSamples(rate,true,true),"Fast rack reference mismatch");
                for(int k=0;k<2000;k++)rack.Process(x,y,128,up,down,false,0,false,false);
                Check(x.SequenceEqual(y) && rack.BufferingSamples==0,"Fast response failed to return to dry");
            }
        });
        test("Tuning response reaches the actual chain and keeps the chosen session profile",()=>{
            var fast=new DspControls(MasterDb:0,AmpBypass:true,Pedals:new(Tuning:new(true,Response:DigitalTuningResponse.Fast)));
            var quality=fast with{Pedals=new(Tuning:new(true))};
            using var fastChain=new DspChain(null,null,48000,fast);using var qualityChain=new DspChain(null,null,48000,quality);
            var x=new float[128];var l=new float[128];var r=new float[128];for(int n=0;n<128;n++)x[n]=(float)(.03*Math.Sin(n*.03));
            for(int k=0;k<500;k++){fastChain.Process(x,l,r,128,fast);qualityChain.Process(x,l,r,128,quality);}
            Check(fastChain.PitchWindowSamples==1295 && qualityChain.PitchWindowSamples==2319,"Profile did not reach the real chain");
            // UI disables profile changes until Stop; the chain freezes its native
            // configuration for the session even if a non-UI caller changes it.
            fastChain.Process(x,l,r,128,quality);Check(fastChain.PitchWindowSamples==1295,"Session profile changed mid-note");
            var c=fast with{Pedals=new(Tuning:new(true,"standard","c-standard",DigitalTuningResponse.Fast))};
            for(int k=0;k<100;k++)fastChain.Process(x,l,r,128,k%2==0?fast:c);
            long allocated=GC.GetAllocatedBytesForCurrentThread();for(int k=0;k<500;k++)fastChain.Process(x,l,r,128,k%2==0?fast:c);
            Check(GC.GetAllocatedBytesForCurrentThread()==allocated && l.All(float.IsFinite),"Chain control changes allocated or failed");
        });
    }
    private static float[] Render(float[] signal,int rate,int shift,bool fast,int block)
    {
        using var rack=new PitchRack(rate,fast);var result=new float[signal.Length];var x=new float[128];var y=new float[128];
        for(int at=0;at<signal.Length;at+=block){int count=Math.Min(block,signal.Length-at);Array.Copy(signal,at,x,0,count);rack.Process(x,y,count,new(),PitchSettings.DropDefault,true,shift,false,false);Array.Copy(y,0,result,at,count);}
        Check(result.All(float.IsFinite),"Non-finite fast output");return result;
    }
    private static int Envelope(float[] signal)
    {
        double energy=0,max=-1;int at=0;for(int n=0;n<signal.Length;n++){energy+=(double)signal[n]*signal[n];if(n>=256)energy-=(double)signal[n-256]*signal[n-256];if(energy>max){max=energy;at=n-128;}}return at;
    }
}
