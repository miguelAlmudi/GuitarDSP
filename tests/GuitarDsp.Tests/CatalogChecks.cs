using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Storage;

internal static class CatalogChecks
{
    private static void Check(bool valid,string message){if(!valid)throw new Exception(message);}
    private static void Throws(Action action){bool threw=false;try{action();}catch{threw=true;}Check(threw,"Expected rejection");}
    public static void Run(Action<string,Action> test,string root,string scratch)
    {
        test("all assets have curated usage, correct IR wording and unchanged file references",()=>{
            string directory=Path.Combine(root,"assets","factory");var assets=FactoryPack.Read(directory);
            Check(assets.Count==85 && assets.All(a=>a.SuggestedUse!=ToneUse.Unspecified && !string.IsNullOrWhiteSpace(a.UsageNotes)),"Missing curation");
            var store=new LocalStore(Path.Combine(scratch,"catalog-labels"));store.SeedFactory(directory);
            var amps=store.List(false);var irs=store.List(true);
            var clean=amps.Single(a=>a.Name=="Fender Twin clean - Tim R");
            Check(clean.UsageLabel=="Clean" && clean.DisplayName.StartsWith("[Clean] ") && clean.ToString()==clean.Name,"Clean label renamed identity");
            Check(amps.Single(a=>a.Name=="Marshall JCM2000 crunch - Tim R").SuggestedUse==ToneUse.Overdrive,"Crunch label");
            Check(amps.Single(a=>a.Name=="5150 high gain - Helga B").SuggestedUse==ToneUse.Distortion,"High gain label");
            Check(amps.Single(a=>a.Name=="EXP Desert Fuzz").SuggestedUse==ToneUse.Fuzz,"Fuzz label");
            Check(irs.All(i=>i.IsCabinet && i.UsageLabel.StartsWith("Sug.: ") && i.MenuDetails.Contains("não cria")),"IR presented as distortion generator");
            var dark=irs.Single(i=>i.Name=="EXP 4x12 Dark Doom");
            Check(store.PresetUse(new(Model:clean.FileName,Ir:dark.FileName))==ToneUse.Clean,"IR changed preset gain category");
            Check(store.PresetUse(new(Model:clean.FileName,AmpBypass:true))==ToneUse.Unspecified,"Bypassed amp mislabeled");
            Check(store.PresetUse(new())==ToneUseGuide.Versatile,"Builtin drive should cover multiple uses");
            Check(new LibraryItem("","Sem IR",IsCabinet:true).UsageLabel=="","None IR needs no suggestion");
            var preset=new Preset("Meu clean",new(Model:clean.FileName,Ir:dark.FileName));
            string json=JsonSerializer.Serialize(preset);
            Check(!json.Contains("DisplayName") && !json.Contains("SuggestedUse") && JsonSerializer.Deserialize<Preset>(json)==preset,"Presentation leaked into preset persistence");
        });
        test("unknown imports are not classified by filename and known content aliases inherit usage",()=>{
            var store=new LocalStore(Path.Combine(scratch,"catalog-aliases"));
            string arbitrary=new string('a',64)+"-Clean Metal NAM.nam";
            File.WriteAllText(Path.Combine(store.Root,"Models",arbitrary),"not used as audio in this metadata test");
            store.SeedFactory(Path.Combine(root,"assets","factory"));
            var item=store.List(false).Single(a=>a.FileName==arbitrary);
            Check(item.SuggestedUse==ToneUse.Unspecified && item.UsageLabel=="Não classificado","Filename guessed as a sound category");
            var source=store.List(false).Single(a=>a.Name=="Fender Twin clean - Tim R");
            string alias=source.FileName[..65]+"Nome pessoal.nam";
            File.Copy(store.Resolve(source.FileName,false),Path.Combine(store.Root,"Models",alias));
            Check(store.List(false).Single(a=>a.FileName==alias).SuggestedUse==ToneUse.Clean,"Known content hash lost its usage");
            string fake=source.FileName[..65]+"Fake clean.nam";File.WriteAllText(Path.Combine(store.Root,"Models",fake),"not that model");
            Check(store.List(false).Single(a=>a.FileName==fake).SuggestedUse==ToneUse.Unspecified,"Filename prefix was trusted without matching content");
        });
        test("Vol.1 upgrades install only new presets, respect personal collisions and preserve deletions",()=>{
            string directory=Path.Combine(root,"assets","factory");var collections=FactoryPack.ReadPresetCollections(directory);
            var old=collections.Single(c=>c.Id=="guitardsp-tonepack-vol1-20261212");
            var second=collections.Single(c=>c.Id=="guitardsp-tonepack-vol2-v0.11");
            var bands=collections.Single(c=>c.Id=="guitardsp-band-starters-v0.15-20261218");
            Check(collections.Count==4 && old.Presets.Count==25 && second.Presets.Count==10 && bands.Presets.Count==16,"Collection versions");
            var store=new LocalStore(Path.Combine(scratch,"catalog-upgrade"));store.SeedFactory(directory);
            var personal=new Preset(second.Presets[0].Name,new(GainDb:4));
            var state=new AppState{LastTone=new(GainDb:7),LastAudio=new("input","output",1,256,20),Presets=[personal],InstalledPacks=[old.Id,bands.Id,"guitardsp-highgain-v0.17-20261219"]};
            var before=state.LastTone;var audio=state.LastAudio;
            Check(store.SeedFactoryPresets(state,directory)==9,"Old deleted presets resurrected or personal preset overwritten");
            Check(state.Presets.Count==10 && state.Presets[0]==personal && state.LastTone==before && state.LastAudio==audio,"Personal state changed");
            state.Presets.RemoveAt(1);store.Save(state);var restored=store.Load();
            Check(store.SeedFactoryPresets(restored,directory)==0 && restored.Presets.Count==9,"New deleted preset resurrected");
        });
        test("legacy manifests remain readable; invalid categories and multi-collection updates reject atomically",()=>{
            string directory=Path.Combine(scratch,"catalog-schema");Directory.CreateDirectory(Path.Combine(directory,"Models"));
            string file=Path.Combine(directory,"Models","fixture.nam");File.WriteAllText(file,"metadata-only fixture");
            string hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
            var asset=new FactoryAsset("model","Models/fixture.nam","Old model","Author","MIT","https://example.test/source","https://example.test/asset",hash,48000,null,"Legacy");
            var node=JsonSerializer.SerializeToNode(new[]{asset})!.AsArray();node[0]!.AsObject().Remove("SuggestedUse");node[0]!.AsObject().Remove("UsageNotes");
            string manifest=Path.Combine(directory,"manifest.json");File.WriteAllText(manifest,node.ToJsonString());
            Check(FactoryPack.Read(directory).Single().SuggestedUse==ToneUse.Unspecified,"Legacy manifest migration");
            node[0]!["SuggestedUse"]=32;File.WriteAllText(manifest,node.ToJsonString());Throws(()=>FactoryPack.Read(directory));
            var store=new LocalStore(Path.Combine(scratch,"catalog-atomic-state"));var state=new AppState{Presets=[new("Personal",new())]};
            File.WriteAllText(Path.Combine(directory,"presets.json"),JsonSerializer.Serialize(new FactoryPresetCollection("old",[new("Good",new())])));
            File.WriteAllText(Path.Combine(directory,"presets-bad.json"),JsonSerializer.Serialize(new FactoryPresetCollection("new",[new("Bad",new(GainDb:99))])));
            Throws(()=>store.SeedFactoryPresets(state,directory));
            Check(state.Presets.Count==1 && state.InstalledPacks.Count==0,"Invalid collection partially mutated user state");
            Throws(()=>FactoryPack.ReadPresets(directory,"../state.json"));Throws(()=>ToneUseGuide.Validate((ToneUse)(-1)));
        });
    }
}
