using GuitarDsp.Core.Storage;

static class ToneBrowserChecks
{
    public static void Run(Action<string,Action> test,string root,string scratch)
    {
        void Check(bool ok,string why){if(!ok)throw new Exception(why);}
        test("Browser category and accent-insensitive word search preserve identity and source data",()=>{
            var entries=new[]{new ToneBrowserEntry("clean","Limpo A",ToneUse.Clean,ToneItemKind.Amp,"Autor Alfa",""),
                new("gain","Distorção B",ToneUse.Distortion,ToneItemKind.Amp,"Marshall",""),
                new("multi","Multi C",ToneUseGuide.Versatile,ToneItemKind.Preset,"",""),new("unknown","Metal Clean name",ToneUse.Unspecified,ToneItemKind.Amp,"","")};
            Check(ToneBrowser.Filter(entries,PresetKinds.Distortion,"distorcao MARSHALL").Single()==entries[1],"Accent/word search");
            Check(ToneBrowser.Filter(entries,PresetKinds.Clean,"").SequenceEqual(entries.Take(1)),"Multi leaked into single category");
            Check(ToneBrowser.Filter(entries,PresetKinds.Unclassified,"").Single().Key=="unknown","Filename guessed as category");
            Check(ToneBrowser.Filter(entries,PresetKinds.All,"missing").Count==0 && ToneBrowser.Filter(entries,PresetKinds.None,"").Count==0,"Empty search");
            Check(ToneBrowser.Filter(entries,PresetKinds.All,"").Select(e=>e.Key).SequenceEqual(entries.Select(e=>e.Key)),"Order/identity changed");
            Check(new ToneBrowserEntry("ir","Cab",ToneUse.Distortion,ToneItemKind.Cabinet,"IR de correspondência espectral","").IsMatch,"Match provenance missing");
            var versatile=new ToneBrowserEntry("versatile","IR",ToneUseGuide.Versatile,ToneItemKind.Cabinet,"","");
            Check(ToneBrowser.MatchesCategory(versatile,PresetKinds.Clean) && ToneBrowser.MatchesCategory(versatile,PresetKinds.Distortion) && ToneBrowser.MatchesCategory(versatile,PresetKinds.Multi),"Suggested IR combinations hidden");
        });
        test("Browser high-gain upgrade adds licensed unique assets and ten presets without replacing personal state",()=>{
            string directory=Path.Combine(root,"assets","factory");var assets=FactoryPack.Read(directory);
            var collection=FactoryPack.ReadPresetCollections(directory).Single(c=>c.Id=="guitardsp-highgain-v0.17-20261219");
            var newFiles=new HashSet<string>(collection.Presets.Select(p=>p.Tone.Model!),StringComparer.OrdinalIgnoreCase);
            Check(newFiles.Count==10 && assets.Count==85,"Unexpected expansion size");
            var store=new LocalStore(Path.Combine(scratch,"browser-upgrade"));store.SeedFactory(directory);
            var personal=new Preset(collection.Presets[0].Name,new(GainDb:5));
            var tone=new Tone(GainDb:3);var audio=new GuitarDsp.Core.Audio.AudioSettings("i","o",0,0,0,true);
            var state=new AppState{LastTone=tone,LastAudio=audio,Presets=[personal],InstalledPacks=FactoryPack.ReadPresetCollections(directory).Where(c=>c.Id!=collection.Id).Select(c=>c.Id).ToList()};
            Check(store.SeedFactoryPresets(state,directory)==9 && state.Presets[0]==personal && state.LastTone==tone && state.LastAudio==audio,"Personal data replaced");
            state.Presets.RemoveAt(1);Check(store.SeedFactoryPresets(state,directory)==0 && state.Presets.Count==9,"Deleted preset resurrected");
            foreach(var p in collection.Presets){Check(p.Usage==ToneUse.Distortion,"Preset use");store.Resolve(p.Tone.Model!,false);store.Resolve(p.Tone.Ir!,true);}
        });
        test("Browser ten high-gain starters render finite non-silent unclipped audio",()=>{
            string directory=Path.Combine(root,"assets","factory");var assets=FactoryPack.Read(directory);
            var presets=FactoryPack.ReadPresetCollections(directory).Single(c=>c.Id=="guitardsp-highgain-v0.17-20261219").Presets;
            var rows=new List<string>{"preset,peak,rms_dbfs,clipped"};var levels=new List<double>();
            foreach(var preset in presets){
                string Resolve(string reference)=>FactoryPack.Resolve(directory,assets.Single(a=>reference.StartsWith(a.Sha256+"-",StringComparison.OrdinalIgnoreCase)));
                using var chain=new GuitarDsp.Core.Dsp.DspChain(Resolve(preset.Tone.Model!),Resolve(preset.Tone.Ir!),48000,preset.Tone.Controls);
                var x=new float[128];var l=new float[128];var r=new float[128];double energy=0,peak=0;int count=0;double[] notes=[82.4069,110,146.8324,195.9977];
                for(int block=0;block<750;block++){
                    for(int n=0;n<128;n++){int at=block*128+n;double phase=2*Math.PI*notes[(at/12000)%4]*at/48000;x[n]=(float)(.04*(Math.Sin(phase)+.3*Math.Sin(2*phase)+.12*Math.Sin(3*phase))*Math.Exp(-(at%12000)/12000.0));}
                    chain.Process(x,l,r,128,preset.Tone.Controls);
                    for(int n=0;n<128;n++){Check(float.IsFinite(l[n]) && float.IsFinite(r[n]),"Invalid output");peak=Math.Max(peak,Math.Max(Math.Abs(l[n]),Math.Abs(r[n])));energy+=(double)l[n]*l[n]+(double)r[n]*r[n];count+=2;}
                }
                Check(peak>1e-5 && chain.Clipped==0 && chain.PitchWindowSamples==0,"Starter silent/clipped or pitch unexpectedly active");
                double level=20*Math.Log10(Math.Sqrt(energy/count));levels.Add(level);
                rows.Add(FormattableString.Invariant($"{preset.Name},{peak:F6},{level:F3},{chain.Clipped}"));
            }
            Check(levels.Max()-levels.Min()<1.5 && levels.All(x=>x is >-35 and <-31),"Starter test levels are inconsistent");
            File.WriteAllLines(Path.Combine(root,"validation","v0.17-highgain-levels.csv"),rows);
        });
    }
}
