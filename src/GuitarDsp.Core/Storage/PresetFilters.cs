using System.Text.Json.Serialization;

namespace GuitarDsp.Core.Storage;

[Flags,JsonConverter(typeof(JsonStringEnumConverter<PresetKinds>))]
public enum PresetKinds { None=0, Clean=1, Overdrive=2, Distortion=4, Fuzz=8, Multi=16, Unclassified=32, All=63 }

public sealed record PresetFilterSettings(PresetKinds Selected=PresetKinds.All)
{
    public static readonly PresetFilterSettings Default=new();
    public void Validate(){if((Selected & ~PresetKinds.All)!=0)throw new InvalidDataException("Filtro de presets inválido.");}
    public bool Matches(ToneUse use)=>(Selected & Kind(use))!=0;
    public static PresetKinds Kind(ToneUse use)
    {
        ToneUseGuide.Validate(use);
        int bits=(int)use;
        if(bits==0)return PresetKinds.Unclassified;
        if((bits & (bits-1))!=0)return PresetKinds.Multi;
        return use switch{ToneUse.Clean=>PresetKinds.Clean,ToneUse.Overdrive=>PresetKinds.Overdrive,
            ToneUse.Distortion=>PresetKinds.Distortion,ToneUse.Fuzz=>PresetKinds.Fuzz,_=>PresetKinds.Unclassified};
    }
}
