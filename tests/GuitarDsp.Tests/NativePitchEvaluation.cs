using GuitarDsp.Core.Dsp;
using NAudio.Dsp;

static class NativePitchEvaluation
{
    public static void Run(string root)
    {
        const int rate=48000;var rows=new List<string>{"analysis_window,synthesis_window,latency_samples,shift,signal,max_error_cents,avg_ms_block,peak"};
        foreach(int window in new[]{1024,2048,4096})foreach(float shift in new[]{-1f,-2f,-4f,-12f,12f})foreach(bool chord in new[]{false,true}) {
            using var pitch=NativePitch.Open(window,512);
            double[] notes=chord?[82.4069,110,138.5913]:[82.4069];
            var input=new float[128];var output=new float[128];var result=new float[rate*2];
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            for(int at=0;at<result.Length;at+=128){int count=Math.Min(128,result.Length-at);
                for(int n=0;n<count;n++){input[n]=0;foreach(double hz in notes)input[n]+=(float)(.06*Math.Sin(2*Math.PI*hz*(at+n)/rate));}
                pitch.Process(input,output,count,shift);Array.Copy(output,0,result,at,count);
            }
            double average=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds/(result.Length/128.0);
            const int size=32768;var fft=new Complex[size];
            for(int i=0;i<size;i++)fft[i].X=result[rate+i]*(float)(.5-.5*Math.Cos(2*Math.PI*i/size));FastFourierTransform.FFT(true,15,fft);
            var mag=fft.Select(v=>(double)v.X*v.X+(double)v.Y*v.Y).ToArray();double error=0;
            foreach(double hz in notes){double expected=hz*Math.Pow(2,shift/12.0);int bin=(int)Math.Round(expected*size/rate);
                int peak=Enumerable.Range(Math.Max(1,bin-4),9).MaxBy(k=>mag[k]);
                double a=Math.Log(Math.Max(1e-30,mag[peak-1])),b=Math.Log(Math.Max(1e-30,mag[peak])),c=Math.Log(Math.Max(1e-30,mag[peak+1]));
                double actual=(peak+.5*(a-c)/(a-2*b+c))*rate/size;
                error=Math.Max(error,Math.Abs(1200*Math.Log2(actual/expected)));
            }
            string row=FormattableString.Invariant($"{window},{512},{pitch.LatencySamples},{shift},{(chord?"chord":"sine")},{error:F4},{average:F6},{result.Max(Math.Abs):F6}");rows.Add(row);Console.WriteLine(row);
        }
        File.WriteAllLines(Path.Combine(root,"artifacts","v0.13-native-pitch-eval.csv"),rows);
    }
}
