using GuitarDsp.Core.Dsp;

namespace GuitarDsp.Core.Audio;

/// <summary>Frame counts in each endpoint's own clock. Capacity is not a latency target.</summary>
public sealed record AudioBufferPlan(int CaptureTargetFrames, int RenderTargetFrames)
{
    public static AudioBufferPlan Create(int inputRate, int dspRate, int outputRate,
        int inputPeriod, int outputPeriod, int outputCapacity, int reserveMs)
    {
        if (inputRate is < 8000 or > 192000 || dspRate is < 8000 or > 192000 || outputRate is < 8000 or > 192000 ||
            inputPeriod < 1 || outputPeriod < 1 || outputCapacity < 1 || reserveMs is < 0 or > 80)
            throw new ArgumentOutOfRangeException(nameof(inputRate), "Invalid buffer plan.");
        // One service period plus block rounding/FIR headroom; preserve the user's extra reserve.
        int capture = Math.Max(inputPeriod, (int)Math.Ceiling((double)outputPeriod * inputRate / outputRate))
            + (int)Math.Ceiling((DspChain.BlockSize + 64.0) * inputRate / dspRate)
            + (int)Math.Ceiling(reserveMs * inputRate / 1000.0);
        // Two engine periods plus 2 ms cover coarse shared-mode wakeups/slow DSP spikes.
        // A large allocated buffer can still be capped; tiny real buffers remain the hard limit.
        int guard = Math.Max((int)Math.Ceiling(reserveMs * outputRate / 1000.0), Math.Max(outputPeriod + (int)Math.Ceiling(.002 * outputRate),
            (int)Math.Ceiling((double)DspChain.BlockSize * outputRate / dspRate + .002 * outputRate)));
        return new(capture, Math.Min(outputCapacity, checked(outputPeriod + guard)));
    }
}

/// <summary>Grows protection on this session's observed scheduling/processing delays; never discards audio.</summary>
public sealed class RenderQueueGuard(int sampleRate, int periodFrames, int capacityFrames, int initialTargetFrames)
{
    public int TargetFrames { get; private set; } = Math.Clamp(initialTargetFrames, 1, capacityFrames);
    public int ProtectionIncreases { get; private set; }
    public int FramesToWrite(int padding) => Math.Max(0, TargetFrames - Math.Clamp(padding, 0, capacityFrames));

    public void ObserveWork(double milliseconds) => Grow(periodFrames + (int)Math.Min(capacityFrames,
        Math.Ceiling((milliseconds * 1.5 + 1) * sampleRate / 1000)));

    public void ObserveServiceGap(double milliseconds)
    {
        // Polling normally runs every half-period; a late wake-up needs additional protection.
        if (milliseconds > 1000.0 * periodFrames / sampleRate / 2 + 1)
            Grow(periodFrames + (int)Math.Min(capacityFrames, Math.Ceiling(milliseconds * sampleRate / 1000)));
    }

    public void ObserveStarvation() => Grow(capacityFrames);

    private void Grow(int frames)
    {
        int next = Math.Min(capacityFrames, frames);
        if (next <= TargetFrames) return;
        TargetFrames = next; ProtectionIncreases++;
    }
}
