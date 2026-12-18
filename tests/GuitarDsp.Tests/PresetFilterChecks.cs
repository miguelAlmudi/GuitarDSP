using System.Text.Json;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Storage;

static class PresetFilterChecks
{
    private static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    private static void Reject(Action body){bool rejected=false;try{body();}catch(InvalidDataException){rejected=true;}Check(rejected,"Expected invalid metadata/filter rejection");}
    public static void Run(Action<string,Action> test,string root,string scratch)
    {
        test("Preset filters keep single categories, Multi and unclassified separate and combine selections with OR",()=>{
            var expected=new[]{PresetKinds.Unclassified,PresetKinds.Clean,PresetKinds.Overdrive,PresetKinds.Multi,
                PresetKinds.Distortion,PresetKinds.Multi,PresetKinds.Multi,PresetKinds.Multi,
                PresetKinds.Fuzz,PresetKinds.Multi,PresetKinds.Multi,PresetKinds.Multi,PresetKinds.Multi,PresetKinds.Multi,PresetKinds.Multi,PresetKinds.Multi};
            for(int use=0;use<16;use++)for(int filter=0;filter<64;filter++)
                Check(new PresetFilterSettings((PresetKinds)filter).Matches((ToneUse)use)==(((PresetKinds)filter & expected[use])!=0),"Filter truth table mismatch");
            Reject(()=>new PresetFilterSettings((PresetKinds)64).Validate());Reject(()=>new PresetFilterSettings((PresetKinds)(-1)).Validate());
            Reject(()=>PresetFilterSettings.Kind((ToneUse)16));
        });
        test("Preset explicit category overrides AMP inference, keeps unknown imports unknown and persists notes",()=>{
            var store=new LocalStore(Path.Combine(scratch,"filter-metadata"));store.SeedFactory(Path.Combine(root,"assets","factory"));
            var crunch=store.List(false).Single(a=>a.Name=="Marshall JCM900 crunch - Tim R");
            var preset=new Preset("Band distortion",new(Model:crunch.FileName),ToneUse.Distortion,"Original starter notes");
            Check(store.PresetUse(preset.Tone)==ToneUse.Overdrive && store.ClassifyPreset(preset)==ToneUse.Distortion,"Explicit intent ignored");
            Check(store.ClassifyPreset(new("Metallica Clean",new(Model:"unknown.nam")))==ToneUse.Unspecified,"Guessed category from band/name");
            Check(store.ClassifyPreset(preset with{Usage=ToneUse.Unspecified})==ToneUse.Unspecified,"Manual unclassified ignored");
            store.Save(new(){Presets=[preset],LastTone=preset.Tone,PresetFilters=new(PresetKinds.Clean|PresetKinds.Distortion)});
            var restored=store.Load();Check(restored.Presets[0]==preset && restored.PresetFilters!.Selected==(PresetKinds.Clean|PresetKinds.Distortion),"Metadata/filter roundtrip");
            Reject(()=>(preset with{Usage=(ToneUse)32}).ValidateMetadata());Reject(()=>(preset with{Notes=new string('x',4001)}).ValidateMetadata());
            var legacy=JsonSerializer.Deserialize<AppState>("{\"Presets\":[{\"Name\":\"Old\",\"Tone\":{}}]}")!;
            Check(legacy.PresetFilters==null && legacy.Presets[0].Usage==null && legacy.Presets[0].Notes==null,"Legacy metadata changed");
            Check(PresetFilterSettings.Default.Selected==PresetKinds.All,"Legacy filters hide presets");
        });
        test("Preset band upgrade is idempotent and preserves collisions, deleted presets, current tone and filters",()=>{
            string factory=Path.Combine(root,"assets","factory");var collections=FactoryPack.ReadPresetCollections(factory);
            var bands=collections.Single(c=>c.Id=="guitardsp-band-starters-v0.15-20261218");
            var store=new LocalStore(Path.Combine(scratch,"bands-upgrade"));store.SeedFactory(factory);
            var personal=new Preset(bands.Presets[0].Name,new(GainDb:3),ToneUse.Fuzz,"My version");
            var state=new AppState{LastTone=new(GainDb:9),LastPresetName=personal.Name,PresetFilters=new(PresetKinds.Fuzz),Presets=[personal],
                InstalledPacks=collections.Where(c=>c.Id!=bands.Id).Select(c=>c.Id).ToList()};
            var before=state.LastTone;Check(store.SeedFactoryPresets(state,factory)==15 && state.Presets[0]==personal,"Personal collision replaced");
            Check(state.LastTone==before && state.LastPresetName==personal.Name && state.PresetFilters!.Selected==PresetKinds.Fuzz,"Upgrade changed live state");
            state.Presets.RemoveAt(1);store.Save(state);var restored=store.Load();
            Check(store.SeedFactoryPresets(restored,factory)==0 && restored.Presets.Count==15,"Deleted band preset resurrected");
        });
        test("Preset invalid metadata rejects a whole collection before mutating personal presets",()=>{
            string folder=Path.Combine(scratch,"filter-atomic");Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"presets.json"),JsonSerializer.Serialize(new FactoryPresetCollection("valid",[new("Good",new())])));
            File.WriteAllText(Path.Combine(folder,"presets-invalid.json"),JsonSerializer.Serialize(new FactoryPresetCollection("invalid",[new("Bad",new(),(ToneUse)32)])));
            var store=new LocalStore(Path.Combine(scratch,"filter-atomic-state"));var state=new AppState{Presets=[new("Personal",new())]};
            Reject(()=>store.SeedFactoryPresets(state,folder));Check(state.Presets.Count==1 && state.InstalledPacks.Count==0,"Partial metadata installation");
            store.Save(new(){PresetFilters=new(PresetKinds.None)});Check(store.Load().PresetFilters!.Selected==PresetKinds.None,"None changed to All");
        });
        test("Preset sixteen band starters resolve licensed assets and process finite non-silent audio without pitch buffering",()=>{
            string factory=Path.Combine(root,"assets","factory");var bands=FactoryPack.ReadPresets(factory,"presets-bands.json")!;
            Check(bands.Presets.Count==16 && bands.Presets.Select(p=>p.Name).Distinct().Count()==16,"Band preset count/names");
            string parent=Path.Combine(Path.GetTempPath(),"GuitarDspBandTests"),folder=Path.Combine(parent,Guid.NewGuid().ToString("N"));
            var rows=new List<string>{"preset,category,peak_linear,rms_dbfs,clipped,pitch_buffering_samples"};
            try {
                var store=new LocalStore(folder);store.SeedFactory(factory);
                const int rate=48000,length=rate*2;var input=new float[128];var l=new float[128];var r=new float[128];double[] notes=[82.4069,110,146.8324,195.9977];
                foreach(var p in bands.Presets){
                    p.ValidateMetadata();LocalStore.ValidateTone(p.Tone);
                    Check(p.Usage is not null && p.Usage!=ToneUse.Unspecified && p.Notes!.Contains("INSPIRADO",StringComparison.Ordinal),"Missing category/origin notes");
                    Check(p.Tone.MasterDb<=-18 && p.Tone.Pedals?.Tuning?.Enabled!=true,"Unsafe starting level or added tuning delay");
                    using var chain=new DspChain(store.Resolve(p.Tone.Model!,false),store.Resolve(p.Tone.Ir!,true),rate,p.Tone.Controls);
                    double peak=0,power=0;
                    for(int at=0;at<length;at+=128){int count=Math.Min(128,length-at);
                        for(int n=0;n<count;n++){
                            int absolute=at+n,part=(absolute/(rate/4))%4;double hz=notes[part];double phase=(absolute%(rate/4))/(double)rate;
                            input[n]=(float)(.04*(1-Math.Exp(-phase*800))*Math.Exp(-phase*10)*(Math.Sin(2*Math.PI*hz*phase)+.3*Math.Sin(4*Math.PI*hz*phase)+.12*Math.Sin(6*Math.PI*hz*phase)));
                        }
                        chain.Process(input,l,r,count,p.Tone.Controls);
                        for(int n=0;n<count;n++){Check(float.IsFinite(l[n]) && float.IsFinite(r[n]),"Non-finite band output");peak=Math.Max(peak,Math.Max(Math.Abs(l[n]),Math.Abs(r[n])));power+=((double)l[n]*l[n]+(double)r[n]*r[n])/2;}
                    }
                    double rms=Math.Sqrt(power/length),db=20*Math.Log10(rms);
                    Check(db is >-33 and <-26 && peak<.98 && chain.Clipped==0 && chain.PitchWindowSamples==0,"Unbalanced/clipped/delayed band preset on the synthetic reference");
                    rows.Add(FormattableString.Invariant($"{p.Name},{p.Usage},{peak:F6},{20*Math.Log10(rms):F3},{chain.Clipped},{chain.PitchWindowSamples}"));
                }
            } finally {
                string allowed=Path.GetFullPath(parent)+Path.DirectorySeparatorChar,target=Path.GetFullPath(folder);
                if(!target.StartsWith(allowed,StringComparison.OrdinalIgnoreCase))throw new Exception("Unsafe test cleanup");
                if(Directory.Exists(target))Directory.Delete(target,true);
            }
            File.WriteAllLines(Path.Combine(root,"validation","v0.15-band-levels.csv"),rows);
            foreach(var row in rows.Skip(1))Console.WriteLine("  "+row);
        });
    }
}
