using System.Diagnostics;
using System.Globalization;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;

static class LiveResponseProfile
{
    // Offline, no device streams. This measures execution time, not physical latency.
    public static void Run(string root)
    {
        var rows=new List<string>{"scenario,profile,mean_ms,p95_ms,max_ms,peak,pitch_buffer_samples,dsp_managed_bytes,total_measured_bytes,first_dsp_allocation_block"};
        string model=Path.Combine(root,"assets","factory","Models","Peavey JSX Ultra - Helga B.nam");
        string ir=Path.Combine(root,"assets","factory","IRs","Jester Brutal 4x12 - Blend 6.wav");
        const int blocks=1125;
        var signal=new float[blocks*128];for(int n=0;n<signal.Length;n++)signal[n]=(float)(.025*(Math.Sin(2*Math.PI*82.4069*n/48000)+.3*Math.Sin(2*Math.PI*164.8138*n/48000)));
        foreach(string scenario in new[]{"up","tuning","filter-envelope","filter-mono","all-full","all-partial"})foreach(string profile in new[]{"quality","fast","live"}) {
            bool all=scenario.StartsWith("all",StringComparison.Ordinal),up=all || scenario=="up",tuning=all || scenario=="tuning";
            bool filter=all || scenario.StartsWith("filter",StringComparison.Ordinal);float mix=scenario=="all-partial"?.5f:1;
            var controls=new DspControls(GainDb:12,MasterDb:-24,LiveResponse:profile=="live",PitchActive:up,DropActive:all,WahActive:all,
                Effects:new(ChorusEnabled:all,DelayEnabled:all,ReverbEnabled:all),
                Pedals:new(Pitch:new(up,12,Mix:mix),Filter:new(filter,scenario=="filter-mono"?FilterMode.MonoSynth:FilterMode.EnvelopeUp),
                    Compressor:new(all),Modulation:new(all,TremoloEnabled:all),Wah:new(all),Drop:new(all,-12,Mix:mix),
                    Tuning:new(tuning,"standard","d-standard",profile=="quality"?DigitalTuningResponse.Quality:DigitalTuningResponse.Fast)));
            using var chain=new DspChain(model,ir,48000,controls);var x=new float[128];var l=new float[128];var r=new float[128];
            // Warm the real signal path as well as silent histories before timing.
            for(int k=0;k<256;k++){Array.Copy(signal,(k%blocks)*128,x,0,128);chain.Process(x,l,r,128,controls);}
            var times=new double[blocks];float peak=0;long dspAllocations=0;int firstAllocation=-1;
            _=Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp());
            long allocations=GC.GetAllocatedBytesForCurrentThread();
            for(int k=0;k<blocks;k++) {
                Array.Copy(signal,k*128,x,0,128);long before=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();
                chain.Process(x,l,r,128,controls);times[k]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                long delta=GC.GetAllocatedBytesForCurrentThread()-before;dspAllocations+=delta;if(delta>0 && firstAllocation<0)firstAllocation=k;
                for(int n=0;n<128;n++){if(!float.IsFinite(l[n]) || !float.IsFinite(r[n]))throw new Exception("Non-finite profile output");peak=Math.Max(peak,Math.Max(Math.Abs(l[n]),Math.Abs(r[n])));}
            }
            allocations=GC.GetAllocatedBytesForCurrentThread()-allocations;Array.Sort(times);
            string row=string.Create(CultureInfo.InvariantCulture,$"{scenario},{profile},{times.Average():F6},{times[(int)(blocks*.95)]:F6},{times[^1]:F6},{peak:F6},{chain.PitchWindowSamples},{dspAllocations},{allocations},{firstAllocation}");
            rows.Add(row);Console.WriteLine(row);
        }
        File.WriteAllLines(Path.Combine(root,"validation","v0.16-effects-profile.csv"),rows);
    }
}
