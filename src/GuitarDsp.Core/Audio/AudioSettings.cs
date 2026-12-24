namespace GuitarDsp.Core.Audio;

public sealed record AudioSettings(string InputId, string OutputId, int InputChannel, int RequestedFrames, int SafetyBufferMs = 10, bool LiveResponse = false);
public sealed record DspControls(float GainDb = 0, float MasterDb = -18, bool AmpBypass = false, bool CabBypass = false, bool Muted = false,
    GuitarDsp.Core.Dsp.EffectSettings? Effects = null, GuitarDsp.Core.Dsp.AmpSettings? Amp = null,
    GuitarDsp.Core.Dsp.NoiseGateSettings? Gate = null, GuitarDsp.Core.Dsp.PedalSettings? Pedals = null, bool PitchActive = false, bool WahActive = false,
    bool DropActive = false, bool LiveResponse = false, float UpAmount=1, float DropAmount=1, float WahAmount=1);
public sealed record DeviceChoice(string Id, string Name, int Channels, int SampleRate, string? InterfaceName = null, string? ContainerId = null,
    int MinPeriodFrames = 0, int DefaultPeriodFrames = 0, int MaxPeriodFrames = 0, int PeriodStepFrames = 0)
{
    public override string ToString() => $"{Name} · {SampleRate / 1000.0:0.#} kHz / {Channels} ch";
}
public sealed record EndpointReport(string Format, string Mode, int PeriodFrames, int BufferFrames,
    double ReportedStreamMs, string? FallbackReason, string SupportedPeriods);
public sealed record EngineReport(int SampleRate, EndpointReport Input, EndpointReport Output, string ModelNote,
    int InputSampleRate = 0, int OutputSampleRate = 0, int SafetyBufferMs = 0,
    int CaptureTargetFrames = 0, int RenderTargetFrames = 0, string SchedulingNote = "", int WetTargetFrames = 0);
public sealed record EngineStats(float InputPeak, float OutputPeak, long UnderflowFrames,
    long DroppedFrames, long Discontinuities, long ClippedSamples, int QueuedFrames, double WorstDspMs,
    float GateReductionDb = 0, double DriftPpm = 0, long TimerPolls = 0,
    double DspLoadPercent = 0, long CapturedFrames = 0, long RenderedFrames = 0,
    int CaptureTargetFrames = 0, int RenderTargetFrames = 0, int OutputPaddingFrames = 0,
    long RenderStarvations = 0, long CaptureWaits = 0, int ProtectionIncreases = 0,
    double WorstServiceMs = 0, double WorstRenderMs = 0, double FirstRenderStarvationMs = -1,
    double RecentDspMs = 0, int ActiveEffects = 0, int PitchWindowSamples = 0, int WetQueuedFrames = 0, int WetTargetFrames = 0);

public static class PeriodSelection
{
    // 0 = lowest supported, -1 = driver default. Positive values are frame requests.
    public static uint Choose(uint min, uint max, uint fundamental, uint @default, int requested)
    {
        if (fundamental == 0 || min == 0 || min > max) throw new ArgumentException("Invalid driver periods");
        ulong first = ((ulong)min + fundamental - 1) / fundamental * fundamental;
        ulong last = (ulong)max / fundamental * fundamental;
        if (first > last) throw new ArgumentException("No legal driver period");
        ulong desired = requested == 0 ? first : requested == -1 ? @default : (uint)Math.Max(1, requested);
        desired = (desired + fundamental - 1) / fundamental * fundamental;
        return (uint)Math.Clamp(desired, first, last);
    }
}
