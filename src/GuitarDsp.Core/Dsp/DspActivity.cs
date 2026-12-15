using GuitarDsp.Core.Audio;

namespace GuitarDsp.Core.Dsp;

public static class DspActivity
{
    public const int ModuleCount=14;
    // Logical enabled modules, including armed pedals. This is not a CPU-cost estimate.
    public static int CountEnabled(DspControls controls,bool hasCabinet)
    {
        var p=controls.Pedals ?? PedalSettings.Default;var fx=controls.Effects ?? EffectSettings.Default;
        var m=p.Modulation ?? ModulationSettings.Default;
        int n=0;
        if(p.Compressor?.Enabled==true)n++;
        if(p.Pitch?.Enabled==true)n++;
        if(p.Drop?.Enabled==true)n++;
        if(p.Tuning?.Enabled==true)n++;
        if(p.Wah?.Enabled==true)n++;
        if(p.Filter?.Enabled==true)n++;
        if(!controls.AmpBypass)n++;
        if(controls.Gate?.Enabled==true)n++;
        if(m.PhaserEnabled)n++;
        if(m.TremoloEnabled)n++;
        if(fx.ChorusEnabled)n++;
        if(fx.DelayEnabled)n++;
        if(fx.ReverbEnabled)n++;
        if(hasCabinet && !controls.CabBypass)n++;
        return n;
    }
}
