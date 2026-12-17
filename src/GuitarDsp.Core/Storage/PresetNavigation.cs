using GuitarDsp.Core.Dsp;

namespace GuitarDsp.Core.Storage;

public static class PresetNavigation
{
    public static int Step(int current,int count,int direction)
    {
        if(direction is not (-1 or 1))throw new ArgumentOutOfRangeException(nameof(direction));
        if(count<=0)return -1;
        if(current<0 || current>=count)return direction>0?0:count-1;
        return (current+direction+count)%count;
    }
    // These resources are fixed when the audio session is constructed. Controls
    // and uniform tuning intervals can otherwise change within the same session.
    public static bool RequiresRestart(Tone current,Tone next)=>
        !string.Equals(current.Model,next.Model,StringComparison.OrdinalIgnoreCase) ||
        !string.Equals(current.Ir,next.Ir,StringComparison.OrdinalIgnoreCase) ||
        (current.Pedals?.Tuning?.Response ?? DigitalTuningResponse.Quality)!=(next.Pedals?.Tuning?.Response ?? DigitalTuningResponse.Quality);

    public static Tone Normalize(Tone tone)
    {
        var p=tone.Pedals ?? PedalSettings.Default;
        return tone with{Effects=tone.Effects ?? EffectSettings.Default,Amp=tone.Amp ?? AmpSettings.Default,
            Gate=tone.Gate ?? NoiseGateSettings.Default,Pedals=new(p.Pitch ?? PitchSettings.Default,p.Filter ?? FilterSettings.Default,
                p.Compressor ?? CompressorSettings.Default,p.Modulation ?? ModulationSettings.Default,p.Wah ?? WahSettings.Default,
                p.Drop ?? PitchSettings.DropDefault,p.Tuning ?? DigitalTuningSettings.Default)};
    }
}
