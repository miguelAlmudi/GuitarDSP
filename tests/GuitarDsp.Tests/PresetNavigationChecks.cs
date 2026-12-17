using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Storage;

static class PresetNavigationChecks
{
    private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Run(Action<string,Action> test,string scratch)
    {
        test("Preset navigation wraps in both directions and handles empty/single/unselected lists",()=>{
            Check(PresetNavigation.Step(-1,0,1)==-1 && PresetNavigation.Step(0,0,-1)==-1,"Empty list");
            Check(PresetNavigation.Step(0,1,1)==0 && PresetNavigation.Step(0,1,-1)==0,"Single preset");
            Check(PresetNavigation.Step(-1,35,1)==0 && PresetNavigation.Step(-1,35,-1)==34,"Unselected cursor");
            int index=0;for(int n=0;n<350;n++)index=PresetNavigation.Step(index,35,1);Check(index==0,"Forward wrap drift");
            for(int n=0;n<350;n++)index=PresetNavigation.Step(index,35,-1);Check(index==0,"Reverse wrap drift");
            Check(PresetNavigation.Step(0,35,-1)==34 && PresetNavigation.Step(34,35,1)==0,"Boundary wrap");
            bool rejected=false;try{PresetNavigation.Step(0,35,0);}catch(ArgumentOutOfRangeException){rejected=true;}Check(rejected,"Invalid direction");
        });
        test("Preset restart plan distinguishes session resources from live controls and legacy defaults",()=>{
            var tone=new Tone(Model:"amp.nam",Ir:"cab.wav");
            Check(PresetNavigation.Normalize(tone)==PresetNavigation.Normalize(PresetNavigation.Normalize(tone)),"Legacy normalization not stable");
            var controls=tone with{GainDb=15,MasterDb=-30,AmpBypass=true,CabBypass=true,Muted=true,Amp=new(BassDb:4),
                Effects=new(ChorusEnabled:true,DelayEnabled:true,ReverbEnabled:true),Gate=new(true),
                Pedals=new(Drop:new(true,-12),Tuning:new(true,"standard","c-standard"))};
            Check(!PresetNavigation.RequiresRestart(tone,controls),"Live controls forced restart");
            Check(!PresetNavigation.RequiresRestart(tone,tone with{Model="AMP.nam",Ir="CAB.wav"}),"Windows file casing forced restart");
            foreach(var changed in new[]{tone with{Model=null},tone with{Model="other.nam"},tone with{Ir=null},tone with{Ir="other.wav"},
                tone with{Pedals=new(Tuning:new(false,Response:DigitalTuningResponse.Fast))}})
                Check(PresetNavigation.RequiresRestart(tone,changed),"Resource/profile change failed to restart");
            Check(!PresetNavigation.RequiresRestart(tone,tone with{Pedals=new(Tuning:DigitalTuningSettings.Default)}),"Legacy quality response forced restart");
        });
        test("Preset last selection persists separately without replacing stored tones or losing legacy state",()=>{
            var store=new LocalStore(Path.Combine(scratch,"preset-navigation"));
            var a=new Preset("01 Clean",new(GainDb:-2));var b=new Preset("02 Drive",new(GainDb:17));
            var state=new AppState{LastTone=b.Tone,LastPresetName=b.Name,Presets=[a,b]};store.Save(state);
            var restored=store.Load();Check(restored.LastPresetName==b.Name && restored.LastTone==b.Tone && restored.Presets.SequenceEqual(new[]{a,b}),"Selection roundtrip changed presets");
            restored.LastTone=restored.LastTone with{GainDb=20};store.Save(restored);
            Check(store.Load().Presets[1].Tone.GainDb==17,"Edited tone silently overwrote preset");
            var legacy=System.Text.Json.JsonSerializer.Deserialize<AppState>("{\"LastTone\":{\"GainDb\":3},\"Presets\":[]}")!;
            Check(legacy.LastPresetName==null && legacy.LastTone.GainDb==3,"Legacy state changed");
        });
    }
}
