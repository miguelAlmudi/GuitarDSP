using GuitarDsp.Core.Dsp;

namespace GuitarDsp.Core.Audio;

public sealed record DuplexBufferPlan(int CaptureTargetFrames,int WetTargetFrames,int InitialWetFrames,int RenderTargetFrames)
{
    public static DuplexBufferPlan Create(int inputRate,int dspRate,int outputRate,int inputPeriod,int outputPeriod,int capacity,int reserveMs)
    {
        var original=AudioBufferPlan.Create(inputRate,dspRate,outputRate,inputPeriod,outputPeriod,capacity,reserveMs);
        int wet=(int)Math.Ceiling(4.0*DspChain.BlockSize*outputRate/dspRate)+(int)Math.Ceiling(reserveMs*outputRate/1000.0);
        // Move reserve from capture to prepared wet audio. Preserve the old total on
        // ordinary endpoints; very small periods keep a minimum input/FIR allowance.
        int capture=Math.Max(128,original.CaptureTargetFrames-(int)Math.Ceiling((double)wet*inputRate/outputRate));
        // Transfer at most one driver's period of output protection only when
        // the user's prepared-audio reserve replaces it. With zero reserve keep
        // the original driver target; one-period startup was not stable there.
        int transfer=Math.Min(outputPeriod,(int)Math.Ceiling(reserveMs*outputRate/1000.0));
        int render=Math.Min(capacity,Math.Max(outputPeriod+(int)Math.Ceiling(outputRate*.002),original.RenderTargetFrames-transfer));
        return new(capture,wet,checked(wet+render),render);
    }
}
