using System.Text.Json;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Storage;
using NAudio.Dsp;

static class LiveResponseChecks
{
    private static void Check(bool value,string why){if(!value)throw new Exception(why);}
    public static void Run(Action<string,Action> test,string scratch)
    {
        test("Live response is opt-in, persists in audio settings and leaves tones intact",()=>{
            var legacy=JsonSerializer.Deserialize<AudioSettings>("{\"InputId\":\"in\",\"OutputId\":\"out\",\"InputChannel\":0,\"RequestedFrames\":0}")!;
            Check(!legacy.LiveResponse,"Legacy audio changed");
            var tone=new Tone(Pedals:new(Tuning:new(true,Response:DigitalTuningResponse.Quality)));
            var store=new LocalStore(Path.Combine(scratch,"live-response"));
            store.Save(new(){LastAudio=legacy with{LiveResponse=true},LastTone=tone,Presets=[new("Quality",tone)]});
            var loaded=store.Load();Check(loaded.LastAudio!.LiveResponse && loaded.LastTone==tone && loaded.Presets[0].Tone==tone,"Audio choice modified presets");
        });
        test("Live USB pairing refuses ambiguous and conflicting device identities",()=>{
            const string a="0aa681dd-e90c-40fb-80d9-9a8fcc65cb58",b="849df8d4-7249-4428-a2c2-565f9f34fce5";
            var input=new DeviceChoice("i","Mic",2,48000,"USBAudio2.0",a);
            var matching=new DeviceChoice("o","Speakers",2,48000,"USBAudio2.0",a);
            var other=matching with{Id="other",ContainerId=b};
            Check(DeviceRouting.MatchingOutput(input,[other,matching])==matching,"Physical pairing failed");
            Check(DeviceRouting.MatchingOutput(input,[other])==null,"Conflicting containers paired");
            Check(DeviceRouting.MatchingOutput(input,[matching,matching with{Id="second"}])==null,"Ambiguous container paired");
            Check(DeviceRouting.MatchingOutput(input with{ContainerId=null},[matching])==matching,"Unique name fallback failed");
            Check(DeviceRouting.MatchingOutput(input with{ContainerId=null},[matching,other])==null,"Duplicate names guessed");
            const string system="00000000-0000-0000-ffff-ffffffffffff";
            Check(DeviceRouting.MatchingOutput(input with{ContainerId=system},[other with{ContainerId=system,InterfaceName="Other"}])==null,"System placeholder treated as hardware");
        });
        test("Live native buffering matches delayed impulse at all supported rates",()=>{
            foreach(int rate in new[]{8000,44100,48000,96000,192000}) {
                using var pitch=NativePitch.OpenProfile(PitchRack.AnalysisSamples(rate,true),PitchRack.SynthesisSamples(rate),2);
                var x=new float[128];var y=new float[128];int impulse=4096,peak=-1;float maximum=0;
                for(int at=0;at<20000;at+=128){Array.Clear(x);if(impulse>=at && impulse<at+128)x[impulse-at]=.2f;pitch.Process(x,y,128,0);
                    for(int n=0;n<128;n++)if(Math.Abs(y[n])>maximum){maximum=Math.Abs(y[n]);peak=at+n;}}
                Check(peak-impulse==pitch.LatencySamples && Math.Abs(maximum-.2)<1e-6,"Native delay mismatch");
                Check(pitch.LatencySamples+PitchRack.Quantum==PitchRack.ReportedBufferingSamples(rate,true,liveResponse:true),"Reported delay mismatch");
            }
        });
        test("Live response retains low notes and chords with arbitrary input partitions",()=>{
            foreach(int rate in new[]{44100,48000})foreach(int shift in new[]{-12,-4,-2,7,12})foreach(bool chord in new[]{false,true}) {
                double[] notes=chord?[82.4069,110,138.5913]:[82.4069];var signal=new float[rate*2];
                for(int n=0;n<signal.Length;n++)for(int j=0;j<notes.Length;j++)signal[n]+=(float)(.03*Math.Sin(2*Math.PI*notes[j]*n/rate+.3*j));
                var output=Render(signal,rate,shift,true,128);var partial=Render(signal,rate,shift,true,73);
                Check(output.SequenceEqual(partial),"Partition changed live response");
                const int size=32768;var fft=new Complex[size];for(int n=0;n<size;n++)fft[n].X=output[rate+n]*(float)(.5-.5*Math.Cos(2*Math.PI*n/size));
                FastFourierTransform.FFT(true,15,fft);var power=fft.Select(v=>(double)v.X*v.X+(double)v.Y*v.Y).ToArray();double worst=0;
                foreach(double hz in notes){double expected=hz*Math.Pow(2,shift/12.0);int bin=(int)Math.Round(expected*size/rate),peak=Enumerable.Range(Math.Max(1,bin-4),9).MaxBy(k=>power[k]);
                    double a=Math.Log(Math.Max(1e-30,power[peak-1])),b=Math.Log(Math.Max(1e-30,power[peak])),c=Math.Log(Math.Max(1e-30,power[peak+1]));
                    double actual=(peak+.5*(a-c)/(a-2*b+c))*rate/size;worst=Math.Max(worst,Math.Abs(1200*Math.Log2(actual/expected)));
                    Check(power[peak]>1e-7 && worst<20,"Missing or mistuned low note/chord");}
                Check(output.Max(Math.Abs)<.7,"Excessive steady-state gain");
                Console.WriteLine($"  Live {rate} Hz, {shift} st, {(chord?"chord":"single")}: {worst:F2} cents; peak {output.Max(Math.Abs):F3}");
            }
        });
        test("Live response reduces actual synthetic attack delay against previous fast tuning",()=>{
            const int rate=48000;foreach(double hz in new[]{82.4069,440.0})foreach(int shift in new[]{-4,-2,12}) {
                var signal=new float[rate*2];for(int n=0;n<signal.Length;n++)signal[n]=(float)(.12*Math.Exp(-.5*Math.Pow((n-rate)/240.0,2))*Math.Sin(2*Math.PI*hz*n/rate));
                var previous=Render(signal,rate,shift,false,128);var live=Render(signal,rate,shift,true,128);
                int source=Envelope(signal),before=Envelope(previous)-source,after=Envelope(live)-source;
                Console.WriteLine($"  Live attack {hz:F2} Hz, {shift} st: previous fast {before/48.0:F2} ms; live {after/48.0:F2} ms (software RMS peak)");
                Check(after>=0 && after<before-250,"Live attack did not become earlier");
                Check(live.Max(Math.Abs)<.3 && live.Max(Math.Abs)>.02,"Excessive or absent transient");
            }
        });
        test("Live shared rack and actual chain stay finite, allocation-free and session-fixed",()=>{
            foreach(int rate in new[]{8000,44100,48000,96000,192000}) {
                using var rack=new PitchRack(rate,liveResponse:true);var x=new float[128];var y=new float[128];
                var up=new PitchSettings(true,12,10,10,.5f);var down=new PitchSettings(true,-12,10,10,.5f);
                for(int k=0;k<300;k++){for(int n=0;n<128;n++)x[n]=(float)(.02*Math.Sin((k*128+n)*.017));rack.Process(x,y,128,up,down,k%3!=0,-4,k%5<3,k%7<4);Check(y.All(float.IsFinite) && y.Max(Math.Abs)<1,"Live transition unstable");}
                long allocated=GC.GetAllocatedBytesForCurrentThread();for(int k=0;k<500;k++)rack.Process(x,y,128,up,down,true,-4,true,true);
                Check(GC.GetAllocatedBytesForCurrentThread()==allocated,"Live rack allocated");
                Check(rack.BufferingSamples==PitchRack.ReportedBufferingSamples(rate,true,liveResponse:true),"Rack delay mismatch");
                for(int k=0;k<2000;k++)rack.Process(x,y,128,up,down,false,0,false,false);
                Check(x.SequenceEqual(y) && rack.BufferingSamples==0,"Live idle failed to return to exact dry");
            }
            var controls=new DspControls(AmpBypass:true,LiveResponse:true,Pedals:new(Tuning:new(true)));
            using var chain=new DspChain(null,null,48000,controls);var i=new float[128];var l=new float[128];var r=new float[128];
            for(int k=0;k<500;k++)chain.Process(i,l,r,128,controls);
            Check(chain.PitchWindowSamples==PitchRack.ReportedBufferingSamples(48000,true,liveResponse:true),"Global mode did not reach chain");
            chain.Process(i,l,r,128,controls with{LiveResponse=false});Check(chain.PitchWindowSamples==PitchRack.ReportedBufferingSamples(48000,true,liveResponse:true),"Profile changed mid-session");
        });
        test("Live Filter Lab reacts earlier to level changes without adding audio buffering",()=>{
            var slow=FilterStep(false);var live=FilterStep(true);
            int before=Settled(slow),after=Settled(live);
            Console.WriteLine($"  Filter Lab amplitude-step settling: previous {before/48.0:F2} ms; live {after/48.0:F2} ms (synthetic output RMS)");
            Check(after<before-200,"Filter output response failed to improve");
            foreach(var mode in Enum.GetValues<FilterMode>()) {
                var settings=new FilterSettings(true,mode,Resonance:6);var filter=new FilterLab(48000,settings);var block=new float[128];
                for(int k=0;k<300;k++){for(int n=0;n<128;n++)block[n]=(float)(.1*Math.Sin((k*128+n)*.02));filter.Process(block,128,settings,true);Check(block.All(float.IsFinite) && block.Max(Math.Abs)<16,"Live filter unstable");}
                long allocated=GC.GetAllocatedBytesForCurrentThread();for(int k=0;k<300;k++)filter.Process(block,128,settings,true);
                Check(GC.GetAllocatedBytesForCurrentThread()==allocated,"Live filter allocated");
            }
        });
    }
    private static float[] Render(float[] signal,int rate,int shift,bool live,int block)
    {
        using var rack=new PitchRack(rate,fastTuning:true,liveResponse:live);var result=new float[signal.Length];var x=new float[128];var y=new float[128];
        for(int at=0;at<signal.Length;at+=block){int count=Math.Min(block,signal.Length-at);Array.Copy(signal,at,x,0,count);rack.Process(x,y,count,new(),PitchSettings.DropDefault,true,shift,false,false);Array.Copy(y,0,result,at,count);}
        Check(result.All(float.IsFinite),"Non-finite output");return result;
    }
    private static int Envelope(float[] signal)
    {
        double energy=0,max=-1;int at=0;for(int n=0;n<signal.Length;n++){energy+=(double)signal[n]*signal[n];if(n>=256)energy-=(double)signal[n-256]*signal[n-256];if(energy>max){max=energy;at=n-128;}}return at;
    }
    private static float[] FilterStep(bool live)
    {
        var settings=new FilterSettings(true,FrequencyHz:300,Sensitivity:3,Depth:1,Mix:1);
        var filter=new FilterLab(48000,settings);var x=new float[128];var output=new float[48000];
        for(int k=0;k<750;k++){for(int n=0;n<128;n++)x[n]=(float)((k<375?.002:.03)*Math.Sin(2*Math.PI*400*(k*128+n)/48000));filter.Process(x,128,settings,live);if(k>=375)Array.Copy(x,0,output,(k-375)*128,128);}
        return output;
    }
    private static int Settled(float[] signal)
    {
        const int span=480;double final=Math.Sqrt(signal.Skip(signal.Length-4800).Average(x=>(double)x*x));double energy=0;int lastBad=0;
        for(int n=0;n<12000;n++){energy+=(double)signal[n]*signal[n];if(n>=span)energy-=(double)signal[n-span]*signal[n-span];if(n>=span && Math.Abs(Math.Sqrt(energy/span)-final)>final*.1)lastBad=n;}
        return lastBad;
    }
}
