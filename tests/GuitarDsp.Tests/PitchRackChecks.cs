using GuitarDsp.Core.Dsp;
using NAudio.Dsp;

static class PitchRackChecks
{
    private static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    public static void Run(Action<string,Action> test)
    {
        test("Rack native neutral delay agrees with report and preserves arbitrary blocks",()=>{
            foreach(int size in new[]{2048,4096}) {
                using var native=NativePitch.Open(size,512);var input=new float[128];var output=new float[128];var result=new float[12000];
                const int impulse=4096;for(int at=0;at<result.Length;at+=128){int count=Math.Min(128,result.Length-at);Array.Clear(input);if(impulse>=at && impulse<at+count)input[impulse-at]=.2f;native.Process(input,output,count,0);Array.Copy(output,0,result,at,count);}
                int peak=Enumerable.Range(0,result.Length).MaxBy(i=>Math.Abs(result[i]));
                Check(peak-impulse==native.LatencySamples && Math.Abs(result[peak]-.2)<1e-6,"Native delay report incorrect");
            }
        });
        test("Rack independent rise/return timing, exact idle dry and aligned partial mixes",()=>{
            using var rack=new PitchRack(48000);var input=Enumerable.Repeat(.1f,4800).ToArray();var output=new float[4800];
            rack.Process(input,output,4800,new(),PitchSettings.DropDefault,false,0,true,true);Check(input.SequenceEqual(output) && rack.BufferingSamples==0,"Idle added latency");
            var up=new PitchSettings(true,12,100,200);var down=new PitchSettings(true,-12,200,100);
            rack.Process(input,output,2400,up,down,false,0,true,true);
            Check(Math.Abs(rack.CurrentUp-6)<.002 && Math.Abs(rack.CurrentDrop+3)<.002,"Independent rise times lost");
            rack.Process(input,output,2400,up,down,false,0,false,false);
            Check(Math.Abs(rack.CurrentUp-4.5)<.003 && Math.Abs(rack.CurrentDrop+1.5)<.003,"Independent return times lost");
            for(int n=0;n<6;n++)rack.Process(input,output,4800,up,down,false,0,false,false);
            Check(input.SequenceEqual(output) && rack.BufferingSamples==0,"Return did not become exact dry");
            var partial=Render(new(true,12,10,10,.5f),new(true,-12,10,10,.5f),false,0,true,true,220);
            var spectrum=Spectrum(partial,48000);double dry=Band(spectrum,220),upper=Band(spectrum,440),lower=Band(spectrum,110);
            Console.WriteLine($"  Partial mix amplitudes: dry {dry:F5}, up {upper:F5}, down {lower:F5}");
            Check(dry>.005 && upper/dry is >.2 and <.9 && lower/dry is >.2 and <.9,"Partial mix voices missing or ignored");
        });
        test("Rack combines full-wet offsets with one latency and preserves chord tuning",()=>{
            var up=new PitchSettings(true,12,10,10);var down=new PitchSettings(true,-12,10,10);
            var combined=Render(up,down,true,-2,true,true,220);var tuning=Render(new(),PitchSettings.DropDefault,true,-2,false,false,220);
            Check(combined.AsSpan(48000).SequenceEqual(tuning.AsSpan(48000)),"Full-wet offsets were not merged into the same transposition");
            using var rack=new PitchRack(48000);var x=new float[128];var y=new float[128];
            for(int n=0;n<1000;n++)rack.Process(x,y,128,up,down,true,-2,true,true);
            Check(rack.ActiveVoices==1 && rack.BufferingSamples==PitchRack.ReportedBufferingSamples(48000,true),"Extra voices or serial latency");
            for(int n=0;n<500;n++)rack.Process(x,y,128,up,down,false,0,true,true);
            Check(rack.BufferingSamples==0,"Cancelling up/down added avoidable delay");
        });
        test("Rack transitions at extreme parameters and sample rates stay finite without hot allocations",()=>{
            foreach(int rate in new[]{8000,44100,48000,96000,192000}) {
                using var rack=new PitchRack(rate);var x=new float[128];var y=new float[128];
                var ups=new[]{new PitchSettings(true,24,10,10,1),new(true,-24,10,10,.5f),new(false)};
                var downs=new[]{new PitchSettings(true,-24,10,10,.5f),new(true,-12,10,10,1),new(false,-12)};
                for(int k=0;k<250;k++){for(int n=0;n<128;n++)x[n]=(float)(.02*Math.Sin((k*128+n)*.03));rack.Process(x,y,128,ups[k%3],downs[k%3],k%2==0,-4,k%5<3,k%7<4);Check(y.All(float.IsFinite) && y.Max(Math.Abs)<2,"Unstable transitions");}
                long start=GC.GetAllocatedBytesForCurrentThread();for(int k=0;k<500;k++)rack.Process(x,y,128,ups[k%3],downs[k%3],k%2==0,-4,k%5<3,k%7<4);
                Check(GC.GetAllocatedBytesForCurrentThread()==start,"Managed allocations in rack");
            }
        });
        test("Rack short synthesis reduces software attack lag against v0.12 reference",()=>{
            const int rate=48000,length=rate*2;var signal=new float[length];
            for(int n=0;n<length;n++)signal[n]=(float)(.2*Math.Exp(-.5*Math.Pow((n-rate)/240.0,2))*Math.Sin(2*Math.PI*440*n/rate));
            foreach(int mode in new[]{0,1,2}) {
                bool tuning=mode!=0,stack=mode==2;
                var settings=new PitchSettings(true,tuning?-2:12,10,10);var old=new PitchPedal(rate,tuning?4096:2048);var oldUp=new PitchPedal(rate);var oldDown=new PitchPedal(rate);using var rack=new PitchRack(rate);
                var a=new float[length];var b=new float[length];var input=new float[128];var y=new float[128];var z=new float[128];
                for(int at=0;at<length;at+=128){int count=Math.Min(128,length-at);Array.Copy(signal,at,input,0,count);old.Process(input,y,count,settings,true);
                    if(stack){oldUp.Process(y,y,count,new(true,12,10,10),true);oldDown.Process(y,y,count,new(true,-12,10,10),true);}
                    rack.Process(input,z,count,stack?new(true,12,10,10):tuning?new():settings,stack?new(true,-12,10,10):PitchSettings.DropDefault,tuning,-2,!tuning || stack,stack);Array.Copy(y,0,a,at,count);Array.Copy(z,0,b,at,count);}
                int source=EnvelopePeak(signal),before=EnvelopePeak(a)-source,after=EnvelopePeak(b)-source;
                Console.WriteLine($"  Software envelope {(stack?"stack":tuning?"tuning":"up")}: v0.12 {before} samples ({before/48.0:F2} ms); new {after} ({after/48.0:F2} ms)");
                Check(after>=0 && after<before-128,"Short synthesis failed to reduce attack lag by at least one DSP block");
            }
        });
    }
    private static float[] Render(PitchSettings up,PitchSettings down,bool tuning,int shift,bool upPressed,bool downPressed,double hz)
    {
        using var rack=new PitchRack(48000);var result=new float[96000];var x=new float[128];var y=new float[128];
        for(int at=0;at<result.Length;at+=128){for(int n=0;n<128;n++)x[n]=(float)(.12*Math.Sin(2*Math.PI*hz*(at+n)/48000));rack.Process(x,y,128,up,down,tuning,shift,upPressed,downPressed);Array.Copy(y,0,result,at,128);}return result;
    }
    private static double[] Spectrum(float[] signal,int offset)
    {
        const int size=32768;var fft=new Complex[size];for(int n=0;n<size;n++)fft[n].X=signal[offset+n]*(float)(.5-.5*Math.Cos(2*Math.PI*n/size));
        FastFourierTransform.FFT(true,15,fft);return fft.Select(c=>Math.Sqrt(c.X*c.X+c.Y*c.Y)).ToArray();
    }
    private static double Band(double[] spectrum,double hz){int bin=(int)Math.Round(hz*32768/48000.0);return Enumerable.Range(bin-2,5).Max(n=>spectrum[n]);}
    private static int EnvelopePeak(float[] signal)
    {
        double energy=0,max=-1;int at=0;for(int n=0;n<signal.Length;n++){energy+=(double)signal[n]*signal[n];if(n>=256)energy-=(double)signal[n-256]*signal[n-256];if(energy>max){max=energy;at=n-128;}}return at;
    }
}
