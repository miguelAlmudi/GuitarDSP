using System.Buffers.Binary;
using System.Text.Json;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Storage;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using GuitarDsp.Core.Tuning;

var root = args.FirstOrDefault(a => !a.StartsWith("--")) ?? Directory.GetCurrentDirectory();
root = Path.GetFullPath(root);
var scratch = Path.Combine(root, "artifacts", "test-data", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
if(args.Contains("--pitch-eval")){NativePitchEvaluation.Run(root);return 0;}
if(args.Contains("--live-profile")){LiveResponseProfile.Run(root);return 0;}
if(args.Contains("--looper-profile")){LooperChecks.Profile(root);return 0;}
int passed = 0, failed = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
void Near(float actual, double expected, double tolerance = 2e-5) => Check(Math.Abs(actual - expected) <= tolerance, $"{actual} != {expected}");
void Test(string name, Action body, bool hardware = false, bool performance = false, bool pack = false) {
    if (args.Contains("--send-only") && !name.StartsWith("Live dual")) return;
    if (args.Contains("--pack-profile")) return;
    if (args.Contains("--duplex-only") && !name.StartsWith("Buffer Duplex",StringComparison.Ordinal)) return;
    if (args.Contains("--presets-only") && !name.StartsWith("Preset ",StringComparison.Ordinal)) return;
    if (args.Contains("--pedals-only") && !name.StartsWith("Pedal ",StringComparison.Ordinal)) return;
    if (args.Contains("--live-only") && !name.StartsWith("Live ",StringComparison.Ordinal)) return;
    if (args.Contains("--browser-only") && !name.StartsWith("Browser ",StringComparison.Ordinal)) return;
    if (args.Contains("--looper-only") && !name.StartsWith("Looper ",StringComparison.Ordinal)) return;
    if (args.Contains("--pack-only") && !pack) return;
    if (args.Contains("--perf-only") && !performance) return;
    if (args.Contains("--audio-only") && !hardware) return;
    if (args.Contains("--queues-only") && !name.StartsWith("Buffer ",StringComparison.Ordinal)) return;
    if (args.Contains("--queue-sim-only") && !name.StartsWith("Buffer simulation",StringComparison.Ordinal)) return;
    try { body(); passed++; Console.WriteLine("PASS " + name); }
    catch (Exception ex) { failed++; Console.WriteLine("FAIL " + name + ": " + ex); }
}
void Throws(Action action) { bool threw = false; try { action(); } catch { threw = true; } Check(threw, "Expected rejection"); }
void WriteWav(string path, float[][] channels, int rate = 48000) {
    using var wav = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(rate, channels.Length));
    for (int n = 0; n < channels[0].Length; n++) foreach (var ch in channels) wav.WriteSample(ch[n]);
}
float[] RunNative(string path, float[] input, bool cab, int block = 128) {
    using var dsp = NativeModel.Open(path, 48000, 128, cab);
    var result = new float[input.Length]; var i = new float[128]; var l = new float[128]; var r = new float[128];
    for (int offset = 0; offset < input.Length; offset += block) {
        int count = Math.Min(block, input.Length - offset); Array.Copy(input, offset, i, 0, count);
        dsp.Process(i, l, r, count); Array.Copy(l, 0, result, offset, count);
        Check(l.Take(count).Concat(r.Take(count)).All(float.IsFinite), "Non-finite output");
    }
    return result;
}
float[] Convolve(float[] input, float[] impulse) {
    var result = new float[input.Length];
    for (int n = 0; n < result.Length; n++) for (int k = 0; k <= n && k < impulse.Length; k++) result[n] += input[n-k] * impulse[k];
    return result;
}
Test("Live dual stereo output, overload recovery and pedal expression",SendChecks.Run);
Test("Driver periods respect minimum, maximum and fundamental", () => {
    Check(PeriodSelection.Choose(48, 448, 4, 448, 0) == 48, "min");
    Check(PeriodSelection.Choose(48, 448, 4, 448, 98) == 100, "round up");
    Check(PeriodSelection.Choose(48, 448, 4, 448, 999) == 448, "clamp");
    Check(PeriodSelection.Choose(48, 448, 4, 448, -1) == 448, "default");
    Throws(() => PeriodSelection.Choose(48, 100, 0, 100, 0));
});
Test("Sample codecs PCM16/24/32 + float32 and non-finite input", () => {
    foreach (int bits in new[] { 16, 24, 32, 0 }) {
        var codec = new SampleCodec(bits == 0 ? WaveFormat.CreateIeeeFloatWaveFormat(48000, 2) : new WaveFormat(48000, bits, 2));
        var bytes = new byte[codec.Bytes];
        foreach (var v in new[] { -.98f, -.5f, 0, .25f, .98f }) { codec.Write(bytes, v); Near(codec.Read(bytes), v, 7e-5); }
    }
    var floating = new SampleCodec(WaveFormat.CreateIeeeFloatWaveFormat(48000, 1));
    Near(floating.Read(BitConverter.GetBytes(float.NaN)), 0);
    var pcm24 = new SampleCodec(new WaveFormat(48000, 24, 1));
    Near(pcm24.Read(new byte[] { 0, 0, 128 }), -1);
});
Test("Bounded queue drops oldest and never grows indefinitely", () => {
    var q = new MonoQueue(3); for (int n = 1; n <= 5; n++) q.Push(n);
    Check(q.Count == 3 && q.Dropped == 2, "bounded");
    for (int n = 3; n <= 5; n++) { Check(q.TryPop(out var v), "pop"); Near(v, n); }
    Check(!q.TryPop(out _), "underflow");
});
var rng = new Random(42);
var stimulus = Enumerable.Range(0, 9001).Select(_ => (float)(rng.NextDouble() * .2 - .1)).ToArray();
Test("Native CAB short FIR / stereo matches reference convolution", () => {
    var impulse = new[] { .5f, .25f, -.125f, .0625f };
    var path = Path.Combine(scratch, "stereo.wav"); WriteWav(path, [impulse, impulse.Select(x => -x).ToArray()]);
    using var model = NativeModel.Open(path, 48000, 128, true);
    var expected = Convolve(stimulus, impulse); var input = new float[128]; var l = new float[128]; var r = new float[128];
    for (int offset = 0; offset < stimulus.Length; offset += 73) {
        var count = Math.Min(73, stimulus.Length-offset); Array.Copy(stimulus, offset, input, 0, count); model.Process(input, l, r, count);
        for (int n = 0; n < count; n++) { Near(l[n], expected[offset+n]); Near(r[n], -expected[offset+n]); }
    }
});
Test("Native partitioned FFT IR matches direct oracle across blocks", () => {
    var impulse = Enumerable.Range(0, 2048).Select(n => (float)(Math.Exp(-n/200.0) * Math.Cos(n*.7) * .01)).ToArray();
    var path = Path.Combine(scratch, "long.wav"); WriteWav(path, [impulse]);
    var expected = Convolve(stimulus, impulse); var actual = RunNative(path, stimulus, true, 113);
    for (int n = 0; n < actual.Length; n++) Near(actual[n], expected[n], 1e-5);
});
Test("IR sample-rate adaptation produces finite reproducible output", () => {
    var path = Path.Combine(scratch, "44100.wav"); WriteWav(path, [[1f, .2f, .1f, .05f]], 44100);
    using var model = NativeModel.Open(path, 48000, 128, true); Check(model.ExpectedRate == 44100, "source rate");
    var a = RunNative(path, stimulus, true); var b = RunNative(path, stimulus, true);
    Check(a.SequenceEqual(b) && a.Any(x => x != 0), "resampling repeatable");
});
Test("Real NAM LSTM, WaveNet A1 and A2 load and process", () => {
    foreach (var name in new[] { "lstm.nam", "wavenet_a1_standard.nam", "A2.nam" }) {
        var path = Path.Combine(root, "vendor", "NeuralAmpModelerCore", "example_models", name);
        var output = RunNative(path, stimulus.Take(1024).ToArray(), false);
        Check(output.Any(x => x != 0), "Expected nonzero " + name);
        var again = RunNative(path, stimulus.Take(1024).ToArray(), false);
        Check(output.SequenceEqual(again), "Reproducible " + name);
    }
});
Test("NAM rate mismatch / invalid models rejected with managed error", () => {
    var path = Path.Combine(root, "vendor", "NeuralAmpModelerCore", "example_models", "lstm.nam");
    Throws(() => { using var _ = NativeModel.Open(path, 44100, 128, false); });
    var bad = Path.Combine(scratch, "bad.nam"); File.WriteAllText(bad, "{}");
    Throws(() => { using var _ = NativeModel.Open(bad, 48000, 128, false); });
});
Test("Independent AMP/CAB bypass, gain/master, output guard", () => {
    var path = Path.Combine(scratch, "half.wav"); WriteWav(path, [[.5f]]);
    var x = Enumerable.Repeat(.2f, 128).ToArray(); var l = new float[128]; var r = new float[128];
    foreach (bool ampBypass in new[] { false, true }) foreach (bool cabBypass in new[] { false, true }) {
        var controls = new DspControls(0, 0, ampBypass, cabBypass);
        using var chain = new DspChain(null, path, 48000, controls);
        for (int b = 0; b < 16; b++) chain.Process(x, l, r, 128, controls);
        var expected = ampBypass ? .2f : MathF.Tanh(.2f*8)*.4f;
        Near(l[^1], expected*(cabBypass ? 1 : .5)); Near(r[^1], l[^1]);
    }
    var loud = new DspControls(36, 6, true, true);
    using var guarded = new DspChain(null, null, 48000, loud);
    for (int b = 0; b < 16; b++) guarded.Process(x, l, r, 128, loud);
    Check(l.All(v => Math.Abs(v) <= .98f) && guarded.Clipped > 0, "Output guard");
});
Test("Library hash import, duplicate detection, Unicode and preset persistence", () => {
    var store = new LocalStore(Path.Combine(scratch, "library"));
    var original = Path.Combine(scratch, "Caixa ação.wav"); WriteWav(original, [[1f, .5f]]);
    var first = store.Import(original, true); var second = store.Import(original, true);
    Check(first.FileName == second.FileName && store.List(true).Count == 1, "deduplicate");
    using var unicode = NativeModel.Open(store.Resolve(first.FileName, true), 48000, 128, true);
    var modelSource = Path.Combine(root, "vendor", "NeuralAmpModelerCore", "example_models", "lstm.nam");
    var importedNam = store.Import(modelSource, false); Check(File.Exists(store.Resolve(importedNam.FileName, false)), "NAM import");
    var tone = new Tone(importedNam.FileName, first.FileName, 3, -15, true, false);
    var state = new AppState { LastTone = tone, Presets = [new("Ensaio", tone)] };
    store.Save(state); var reload = store.Load(); Check(reload.Presets.Single().Tone == tone, "JSON roundtrip");
    Throws(() => store.Resolve("../outside.wav", true));
    File.WriteAllText(Path.Combine(store.Root, "state.json"), "broken");
    Check(store.Load().Presets.Count == 0 && store.LoadWarning != null, "corrupt backup");
});
Test("Malformed WAV and oversized IR rejected during import", () => {
    var store = new LocalStore(Path.Combine(scratch, "rejects"));
    var path = Path.Combine(scratch, "oversized.wav"); WriteWav(path, [new float[48001]]);
    Throws(() => store.Import(path, true));
    var malformed = Path.Combine(scratch, "broken.wav"); File.WriteAllText(malformed, "RIFFbroken");
    Throws(() => store.Import(malformed, true));
    Check(store.List(true).Count == 0, "Invalid files not imported");
});
Test("Factory pack: hashes, native compatibility, stereo IRs and idempotent menus", () => {
    var directory = Path.Combine(root, "assets", "factory");
    var assets = FactoryPack.Read(directory);
    Check(assets.Count(a => a.Kind == "model") == 45 && assets.Count(a => a.Kind == "ir") == 40, "Expected 45 NAMs and 40 IRs");
    Check(assets.Select(a=>a.Sha256).Distinct(StringComparer.OrdinalIgnoreCase).Count()==assets.Count,"Duplicate content in pack");
    foreach (var asset in assets) {
        var path = FactoryPack.Resolve(directory, asset);
        using var model = NativeModel.Open(path, 48000, 128, asset.Kind == "ir");
        var processed = RunNative(path, stimulus, asset.Kind == "ir", 113);
        Check(processed.All(float.IsFinite) && processed.Any(x => Math.Abs(x) > 1e-8f), "Factory audio " + asset.Name);
        if (asset.Kind == "model") {
            if(asset.TrainingSampleRate is {} expected) Near((float)model.ExpectedRate,expected,1);
            else Check(model.ExpectedRate < 0,"Legacy model rate must not be invented");
        }
        else {
            using var wav = new WaveFileReader(path);
            Check(wav.TotalTime.TotalSeconds <= 1 && wav.WaveFormat.SampleRate == asset.TrainingSampleRate, "IR limits and source rate");
        }
        Console.WriteLine("  Factory verified: " + asset.Name);
    }
    var store = new LocalStore(Path.Combine(scratch, "factory-library"));
    var previous = new AppState { LastTone = new(GainDb: 7, MasterDb: -23), Presets = [new("Existing", new())] };
    store.Save(previous);
    store.SeedFactory(directory); var files = store.List(false).Concat(store.List(true)).ToArray();
    store.SeedFactory(directory);
    Check(store.List(false).Count == 45 && store.List(true).Count == 40 && files.All(x => x.Details != null), "Menu items and credits");
    Check(store.Load().LastTone == previous.LastTone && store.Load().Presets.Count == 1, "Do not replace user settings");
},pack:true);
Test("Tone pack presets preserve personal state, collisions and deletion across restarts",()=>{
    string directory=Path.Combine(root,"assets","factory");
    var pack=FactoryPack.ReadPresets(directory)!;Check(pack.Presets.Count==25,"Preset count");
    var allPresets=FactoryPack.ReadPresetCollections(directory).SelectMany(p=>p.Presets).ToArray();
    Check(allPresets.Length==61,"Expanded preset count");
    // The MinGW native filesystem has a legacy path-length limit. Use a short isolated
    // library like the real AppData library, not the deeply nested source checkout.
    string temporaryParent=Path.Combine(Path.GetTempPath(),"GuitarDspPackTests");
    string temporaryLibrary=Path.Combine(temporaryParent,Guid.NewGuid().ToString("N"));
    try {
    var store=new LocalStore(temporaryLibrary);store.SeedFactory(directory);
    var personal=new Preset(pack.Presets[0].Name,new(GainDb:3));
    var state=new AppState{LastTone=new(GainDb:6,MasterDb:-26),LastAudio=new("i","o",1,256,20),Presets=[personal]};
    Tone tone=state.LastTone;AudioSettings audio=state.LastAudio;
    Check(store.SeedFactoryPresets(state,directory)==60,"Collision should be preserved");
    Check(state.Presets[0]==personal && state.LastTone==tone && state.LastAudio==audio,"Personal configuration overwritten");
    Check(store.SeedFactoryPresets(state,directory)==0 && state.Presets.Count==61,"Duplicate seeding");
    foreach(var preset in allPresets) {
        LocalStore.ValidateTone(preset.Tone);Check(preset.Tone.MasterDb<=-18,"Starting master too high");
        if(preset.Name.StartsWith("PACK ",StringComparison.Ordinal))Check(preset.Tone.Gate?.Enabled!=true,"Original neutral presets changed");
        using var chain=new DspChain(store.Resolve(preset.Tone.Model!,false),store.Resolve(preset.Tone.Ir!,true),48000,preset.Tone.Controls);
        var input=Enumerable.Repeat(.02f,128).ToArray();var l=new float[128];var r=new float[128];
        for(int n=0;n<5;n++)chain.Process(input,l,r,128,preset.Tone.Controls);
        Check(l.Concat(r).All(float.IsFinite),"Preset produced invalid samples");
    }
    state.Presets.RemoveAt(1);store.Save(state);var restored=store.Load();
    Check(store.SeedFactoryPresets(restored,directory)==0 && restored.Presets.Count==60,"Deleted preset reappeared");
    } finally {
        string allowed=Path.GetFullPath(temporaryParent)+Path.DirectorySeparatorChar;
        string target=Path.GetFullPath(temporaryLibrary);
        if(!target.StartsWith(allowed,StringComparison.OrdinalIgnoreCase))throw new Exception("Unsafe test cleanup target");
        if(Directory.Exists(target))Directory.Delete(target,true);
    }
},pack:true);
Test("Tone pack experiments have explicit provenance, quiet silence and distinct dynamics",()=>{
    var assets=FactoryPack.Read(Path.Combine(root,"assets","factory"));
    var experimental=assets.Where(a=>a.Kind=="model"&&a.OriginType=="experimental").ToArray();
    Check(experimental.Length==5 && assets.Count(a=>a.Kind=="ir"&&a.OriginType=="experimental")==7,"Experimental count");
    double Ratio(string name) {
        string path=FactoryPack.Resolve(Path.Combine(root,"assets","factory"),experimental.Single(a=>a.Name==name));
        var quiet=RunNative(path,new float[2048],false);Check(quiet.Max(Math.Abs)<.00001,"Experimental DC/silence");
        var low=RunNative(path,Enumerable.Range(0,12000).Select(n=>(float)(.01*Math.Sin(2*Math.PI*220*n/48000))).ToArray(),false);
        var high=RunNative(path,Enumerable.Range(0,12000).Select(n=>(float)(.15*Math.Sin(2*Math.PI*220*n/48000))).ToArray(),false);
        double Rms(float[] values)=>Math.Sqrt(values.Skip(4000).Average(v=>(double)v*v));
        Check(high.All(v=>Math.Abs(v)<1.5),"Experimental unbounded output");return Rms(high)/Rms(low);
    }
    foreach(var asset in experimental) Check(asset.Name.StartsWith("EXP ") && asset.License=="MIT" && asset.TrainingSampleRate==48000,"Mislabelled experimental asset");
    double clean=Ratio("EXP American Clean"),fuzz=Ratio("EXP Desert Fuzz");
    Check(clean>fuzz*1.5,"Experimental models lack different gain dynamics");
    Console.WriteLine($"  Dynamics high/low: clean {clean:F2}, fuzz {fuzz:F2}");
    Check(assets.Where(a=>a.OriginType=="digital-modeler").All(a=>a.Name.Contains("Axe-Fx")),"Digital source must be visible in menu");
},pack:true);
Test("Tone pack synthetic IRs have the specified band limiting and cabinet variety",()=>{
    string directory=Path.Combine(root,"assets","factory");var assets=FactoryPack.Read(directory);
    double Gain(string name,double frequency) {
        string path=FactoryPack.Resolve(directory,assets.Single(a=>a.Name==name));
        var signal=Enumerable.Range(0,24000).Select(n=>(float)(.1*Math.Sin(2*Math.PI*frequency*n/48000))).ToArray();
        var output=RunNative(path,signal,true);
        return Math.Sqrt(output.Skip(12000).Average(v=>(double)v*v))/(.1/Math.Sqrt(2));
    }
    double middle=Gain("EXP 1x12 Open Bright",1000);
    Check(middle>.1 && Gain("EXP 1x12 Open Bright",25)<middle*.15 && Gain("EXP 1x12 Open Bright",18000)<middle*.15,"Expected cabinet band pass");
    Check(Gain("EXP 4x12 Modern Tight",8000)>Gain("EXP 4x12 Dark Doom",8000)*1.5,"Dark and modern cabinets should differ");
    using var stereo=new WaveFileReader(FactoryPack.Resolve(directory,assets.Single(a=>a.Name=="EXP 2x12 Stereo Wide")));
    Check(stereo.WaveFormat.Channels==2,"Stereo experimental IR");
},pack:true);
Test("FX off preserves stereo dry samples exactly, with zero block delay", () => {
    var fx = new StereoEffects(48000, EffectSettings.Default);
    var l = stimulus.Take(128).ToArray(); var r = l.Select(x => -x).ToArray();
    var expectedL = (float[])l.Clone(); var expectedR = (float[])r.Clone();
    fx.Process(l, r, l.Length, EffectSettings.Default);
    Check(l.SequenceEqual(expectedL) && r.SequenceEqual(expectedR), "Dry identity");
});
float[][] RenderEffects(EffectSettings settings, float[] input, int blockSize = 128, int rate = 48000)
{
    var fx = new StereoEffects(rate, settings); var output = new[] { new float[input.Length], new float[input.Length] };
    var l = new float[blockSize]; var r = new float[blockSize];
    for (int offset = 0; offset < input.Length; offset += blockSize) {
        var count = Math.Min(blockSize, input.Length - offset);
        Array.Copy(input, offset, l, 0, count); Array.Copy(input, offset, r, 0, count);
        fx.Process(l, r, count, settings); Array.Copy(l, 0, output[0], offset, count); Array.Copy(r, 0, output[1], offset, count);
    }
    return output;
}
Test("Delay echoes occur at selected time with geometric feedback", () => {
    var impulse = new float[10000]; impulse[0] = 1;
    var settings = new EffectSettings(DelayEnabled: true, DelayTimeMs: 50, DelayFeedback: .5f, DelayMix: .5f);
    var audio = RenderEffects(settings, impulse);
    Near(audio[0][0], .5); Near(audio[0][2400], .5); Near(audio[0][4800], .25); Near(audio[0][7200], .125);
    Check(audio[0].SequenceEqual(audio[1]), "Symmetric stereo delay");
    Check(audio[0].Where((_, n) => n % 2400 != 0).All(x => Math.Abs(x) < 1e-6f), "No unrelated echoes");
});
Test("Chorus has immediate dry signal and modulated stereo wet signal", () => {
    var impulse = new float[6000]; impulse[0] = 1;
    var output = RenderEffects(new(ChorusEnabled: true), impulse);
    Near(output[0][0], .75); Near(output[1][0], .75);
    Check(output[0].Skip(100).Any(x => x != 0), "Delayed wet branch");
    Check(!output[0].SequenceEqual(output[1]), "Stereo modulation");
});
Test("Room reverb has a finite decaying diffuse tail at 44.1/48/96 kHz", () => {
    foreach (int rate in new[] { 44100, 48000, 96000 }) {
        var impulse = new float[rate * 5]; impulse[0] = 1;
        var output = RenderEffects(new(ReverbEnabled: true, ReverbDecaySeconds: 1.2f, ReverbMix: .3f), impulse, rate: rate);
        double Energy(int start, int count) => output[0].Skip(start).Take(count).Sum(x => (double)x*x);
        Near(output[0][0], .7); Check(output.SelectMany(x => x).All(float.IsFinite), "Finite tail");
        Check(Energy(rate/10, rate/2) > 1e-7 && Energy(rate*4, rate/2) < Energy(rate/10, rate/2) * .01, "Decay");
        Check(!output[0].SequenceEqual(output[1]), "Stereo diffusion");
    }
});
Test("FX output is invariant across partial block sizes", () => {
    var settings = new EffectSettings(ChorusEnabled: true, DelayEnabled: true, ReverbEnabled: true);
    var a = RenderEffects(settings, stimulus, 128); var b = RenderEffects(settings, stimulus, 31);
    Check(a[0].SequenceEqual(b[0]) && a[1].SequenceEqual(b[1]), "Partition independence");
});
Test("Realtime FX processing allocates no managed memory after warmup", () => {
    var settings = new EffectSettings(ChorusEnabled: true, DelayEnabled: true, ReverbEnabled: true);
    var fx = new StereoEffects(48000, settings); var l = new float[128]; var r = new float[128];
    for (int n = 0; n < 100; n++) fx.Process(l, r, 128, settings);
    long before = GC.GetAllocatedBytesForCurrentThread();
    for (int n = 0; n < 1000; n++) fx.Process(l, r, 128, settings);
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    Check(bytes == 0, "Allocated bytes: " + bytes);
});
Test("FX preset persistence, legacy v0.1 migration and invalid controls", () => {
    var effects = new EffectSettings(ChorusEnabled: true, DelayEnabled: true, DelayTimeMs: 420, ReverbEnabled: true);
    var store = new LocalStore(Path.Combine(scratch, "fx-presets"));
    var tone = new Tone(Effects: effects); store.Save(new() { LastTone = tone, Presets = [new("Atmosphere", tone)] });
    Check(store.Load().LastTone.Effects == effects && store.Load().Presets[0].Tone.Effects == effects, "FX JSON roundtrip");
    File.WriteAllText(Path.Combine(store.Root, "state.json"), "{\"Version\":1,\"LastTone\":{\"GainDb\":4,\"MasterDb\":-15},\"Presets\":[]}");
    var legacy = store.Load(); Check(legacy.LastTone.GainDb == 4 && legacy.LastTone.Effects == null, "Legacy unchanged; FX default to off");
    Throws(() => new EffectSettings(DelayFeedback: .99f).Validate());
    Throws(() => new EffectSettings(ReverbMix: float.NaN).Validate());
    Throws(() => LocalStore.ValidateTone(new(Effects: new(ChorusRateHz: 99))));
});
Test("Amp EQ neutral and bypass preserve samples", () => {
    var normal = new ToneStack(48000, AmpSettings.Default);
    var copy = (float[])stimulus.Clone(); normal.Process(copy, copy.Length, AmpSettings.Default);
    Check(copy.SequenceEqual(stimulus), "Neutral EQ must be exact unity");
    var boosted = new AmpSettings(BassDb: 12, MidDb: -8, TrebleDb: 9, PresenceDb: 6, DepthDb: 7);
    copy = (float[])stimulus.Clone(); var bypassed = new ToneStack(48000, boosted);
    bypassed.Process(copy, copy.Length, boosted, bypass: true);
    Check(copy.SequenceEqual(stimulus), "AMP bypass must not retain EQ");
    copy = (float[])stimulus.Clone(); normal.Process(copy, copy.Length, boosted with { EqEnabled = false });
    Check(copy.SequenceEqual(stimulus), "EQ disabled at neutral");
});
double ToneResponseDb(AmpSettings settings, double frequency, int rate = 48000)
{
    var signal = Enumerable.Range(0, rate).Select(n => (float)(.02 * Math.Sin(2 * Math.PI * frequency * n / rate))).ToArray();
    var filter = new ToneStack(rate, settings); filter.Process(signal, signal.Length, settings);
    double energy = 0; for (int n = rate/2; n < rate; n++) energy += signal[n] * (double)signal[n];
    return 20 * Math.Log10(Math.Sqrt(energy / (rate-rate/2)) / (.02 / Math.Sqrt(2)));
}
Test("Bass/Mid/Treble/Presence/Depth match independent sine/RMS expectations", () => {
    foreach (int rate in new[] { 44100, 48000, 96000 }) {
        var bass = new AmpSettings(BassDb: 6); var treble = new AmpSettings(TrebleDb: 6);
        Check(ToneResponseDb(bass, 40, rate) > 5.5 && Math.Abs(ToneResponseDb(bass, 8000, rate)) < .1, "Bass frequency selectivity");
        Check(Math.Abs(ToneResponseDb(new(MidDb: 6), 750, rate) - 6) < .04, "Mid gain at center");
        Check(ToneResponseDb(treble, 10000, rate) > 5.5 && Math.Abs(ToneResponseDb(treble, 40, rate)) < .1, "Treble frequency selectivity");
        Check(ToneResponseDb(new(PresenceDb: 6), 14000, rate) > 5.5, "Presence high shelf");
        Check(ToneResponseDb(new(DepthDb: 6), 25, rate) > 5.5, "Depth low shelf");
        Check(Math.Abs(ToneResponseDb(new(MidDb: -6), 750, rate) + 6) < .04, "Mid cut");
    }
});
Test("EQ changes are partition-independent, bounded and allocate no hot-path memory", () => {
    var start = new AmpSettings(BassDb: 5, MidDb: -3, TrebleDb: 4, PresenceDb: -2, DepthDb: 3);
    var changed = new AmpSettings(BassDb: -12, MidDb: 12, TrebleDb: -12, PresenceDb: 9, DepthDb: -9);
    float[] Render(int blockSize) {
        var tone = new ToneStack(48000, start); var output = new float[stimulus.Length]; var block = new float[blockSize];
        for (int offset = 0; offset < stimulus.Length;) {
            int count = Math.Min(blockSize, Math.Min(stimulus.Length-offset, offset < 4000 ? 4000-offset : stimulus.Length-offset));
            Array.Copy(stimulus, offset, block, 0, count); tone.Process(block, count, offset < 4000 ? start : changed);
            Array.Copy(block, 0, output, offset, count); offset += count;
        }
        return output;
    }
    var a = Render(128); var b = Render(17);
    Check(a.SequenceEqual(b) && a.All(x => float.IsFinite(x) && Math.Abs(x) < 20), "State and transition stability");
    var stack = new ToneStack(48000, start); var drive = new BasicDrive(48000, start); var input = new float[128]; var output = new float[128];
    for (int n=0; n<100; n++) { drive.Process(input, output, 128, changed); stack.Process(output, 128, changed); }
    long allocated = GC.GetAllocatedBytesForCurrentThread();
    for (int n=0; n<1000; n++) { drive.Process(input, output, 128, n % 2 == 0 ? start : changed); stack.Process(output, 128, n % 2 == 0 ? start : changed); }
    Check(GC.GetAllocatedBytesForCurrentThread() - allocated == 0, "Managed allocations in amp controls");
});
Test("Builtin Bright and Sag act on audio and neutral drive is backwards compatible", () => {
    var drive = new BasicDrive(48000, AmpSettings.Default); var input = stimulus.Take(128).ToArray(); var output = new float[128];
    drive.Process(input, output, 128, AmpSettings.Default);
    for (int n = 0; n < 128; n++) Near(output[n], MathF.Tanh(input[n]*8)*.4f, 0);
    var sagSettings = new AmpSettings(Sag: 10); var sag = new BasicDrive(48000, sagSettings);
    Array.Fill(input, .2f); for (int block = 0; block < 400; block++) sag.Process(input, output, 128, sagSettings);
    Check(output[^1] < MathF.Tanh(.2f*8)*.4f - .02f, "Sag should reduce sustained drive");
    var sine = Enumerable.Range(0, 48000).Select(n => (float)(.001 * Math.Sin(2*Math.PI*8000*n/48000))).ToArray();
    var bright = new BasicDrive(48000, new(Bright: 10)); var normal = new BasicDrive(48000, AmpSettings.Default);
    var brightAudio = new float[sine.Length]; var flatAudio = new float[sine.Length];
    bright.Process(sine, brightAudio, sine.Length, new(Bright: 10)); normal.Process(sine, flatAudio, sine.Length, AmpSettings.Default);
    Check(brightAudio.Sum(x => (double)x*x) > flatAudio.Sum(x => (double)x*x) * 3, "Bright should boost high-frequency energy before distortion");
});
float[] RenderAmpChain(string? model, DspControls controls)
{
    using var chain = new DspChain(model, null, 48000, controls);
    var result = new float[stimulus.Length]; var input = new float[128]; var l = new float[128]; var r = new float[128];
    for (int offset = 0; offset < result.Length; offset += 128) {
        int count = Math.Min(128, result.Length - offset); Array.Copy(stimulus, offset, input, 0, count);
        chain.Process(input, l, r, count, controls); Array.Copy(l, 0, result, offset, count);
    }
    return result;
}
Test("NAM ignores unsupported Bright/Sag; bypass ignores amp EQ and volume", () => {
    var model = Path.Combine(root, "vendor", "NeuralAmpModelerCore", "example_models", "lstm.nam");
    var neutral = RenderAmpChain(model, new()); var unsupported = RenderAmpChain(model, new(Amp: new(Bright: 10, Sag: 10)));
    Check(neutral.SequenceEqual(unsupported), "Unsupported NAM knobs must not act");
    var reference = RenderAmpChain(null, new(AmpBypass: true));
    var bypassed = RenderAmpChain(null, new(AmpBypass: true, Amp: new(BassDb: 12, MidDb: -12, TrebleDb: 12, PresenceDb: 9, DepthDb: 9, VolumeDb: 12, Bright: 10, Sag: 10)));
    Check(reference.SequenceEqual(bypassed), "Bypassed amp controls must not act");
    var quiet = RenderAmpChain(null, new()); var loud = RenderAmpChain(null, new(Amp: new(VolumeDb: 6)));
    for (int n = 0; n < quiet.Length; n++) Near(loud[n], quiet[n] * Math.Pow(10, 6/20.0), 2e-6);
});
Test("Control capabilities and preset migration are explicit and persisted", () => {
    Check(AmpControlSupport.For(true, false, true) == new AmpControlSupport(true,true,true,true), "Builtin capabilities");
    Check(AmpControlSupport.For(false, false, true) == new AmpControlSupport(true,true,false,false), "NAM capabilities");
    Check(AmpControlSupport.For(false, false, false) == new AmpControlSupport(false,true,false,false), "EQ toggle");
    Check(AmpControlSupport.For(true, true, true) == new AmpControlSupport(false,false,false,false), "Bypass capabilities");
    var settings = new AmpSettings(BassDb: 4, MidDb: -2, TrebleDb: 3, PresenceDb: 1, DepthDb: -3, VolumeDb: -2, Bright: 6, Sag: 4);
    var store = new LocalStore(Path.Combine(scratch, "amp-presets")); var tone = new Tone(Amp: settings);
    store.Save(new() {LastTone=tone, Presets=[new("Amp face",tone)]});
    Check(store.Load().LastTone.Amp == settings && store.Load().Presets[0].Tone.Amp == settings, "Amp JSON roundtrip");
    File.WriteAllText(Path.Combine(store.Root, "state.json"), "{\"Version\":1,\"LastTone\":{\"GainDb\":4,\"MasterDb\":-15},\"Presets\":[]}");
    Check(store.Load().LastTone.Amp == null && store.Load().LastTone.GainDb == 4, "Legacy presets keep gain and default to neutral EQ");
    Throws(() => new AmpSettings(PresenceDb: float.NaN).Validate()); Throws(() => new AmpSettings(BassDb: 99).Validate());
});
Test("Tuning catalogue: standard, drops, open and seven-string targets", () => {
    Check(TuningCatalog.Get("standard").Notes.SequenceEqual(new[]{40,45,50,55,59,64}), "Standard strings");
    Check(TuningCatalog.Get("drop-d").Notes.SequenceEqual(new[]{38,45,50,55,59,64}), "Drop D strings");
    Check(TuningCatalog.Get("drop-c").Notes.SequenceEqual(new[]{36,43,48,53,57,62}), "Drop C strings");
    Check(TuningCatalog.Get("seven-drop-a").Notes.SequenceEqual(new[]{33,40,45,50,55,59,64}), "Drop A seven strings");
    Check(TuningCatalog.All.Count == 16 && TuningCatalog.All.Select(t=>t.Id).Distinct().Count() == 16, "Unique selectable tunings");
    Check(Math.Abs(TuningMath.Frequency(40)-82.406889) < .00001 && Math.Abs(TuningMath.Frequency(36)-65.406391) < .00001, "Reference frequencies");
    Check(TuningMath.NoteName(39,true) == "Eb2" && TuningMath.NoteName(64) == "E4", "Octave labels");
});
Test("Tuner cents, manual string, calibration and octave handling", () => {
    var standard = TuningCatalog.Get("standard");
    var high = TuningMath.Target(TuningMath.Frequency(40)*Math.Pow(2,17/1200.0), standard);
    Check(high.StringNumber == 6 && Math.Abs(high.Cents-17) < 1e-6, "Positive cents");
    var low = TuningMath.Target(TuningMath.Frequency(36)*Math.Pow(2,-23/1200.0), TuningCatalog.Get("drop-c"), 0);
    Check(low.Midi == 36 && Math.Abs(low.Cents+23) < 1e-6, "Manual target and negative cents");
    var octave = TuningMath.Target(TuningMath.Frequency(52), standard, 0);
    Check(Math.Abs(octave.Cents-1200) < 1e-6, "Wrong octave is not in tune");
    var calibrated = TuningMath.Target(TuningMath.Frequency(40,442), standard, 0, 442);
    Check(Math.Abs(calibrated.Cents) < 1e-6, "A4 calibration");
    var chromatic = TuningMath.Target(440,TuningCatalog.Get("chromatic")); Check(chromatic.Midi == 69 && chromatic.StringNumber == 0,"Chromatic mode");
    Throws(()=>TuningMath.Target(0,standard)); Throws(()=>new TunerPreferences(ReferenceA4:451).Validate());
});
float[] TunerSignal(double frequency, double rate, double amplitude = .2, double phase = .3)
{
    return Enumerable.Range(0,PitchDetector.FrameSize).Select(n=>(float)(amplitude*Math.Sin(2*Math.PI*frequency*n/rate+phase))).ToArray();
}
Test("Pitch detector covers all open strings and cents offsets at decimated rates", () => {
    double worst = 0;
    foreach (double rate in new[]{8000.0,11025.0,12000.0}) {
        var detector = new PitchDetector(rate);
        foreach (int midi in TuningCatalog.All.SelectMany(t=>t.Notes).Distinct()) foreach (int cents in new[]{-19,0,17}) {
            double hz = TuningMath.Frequency(midi)*Math.Pow(2,cents/1200.0);
            var estimate = detector.Analyze(TunerSignal(hz,rate));
            Check(estimate.HasPitch, $"No pitch for MIDI {midi} at {rate}");
            double error = Math.Abs(1200*Math.Log2(estimate.Frequency/hz)); worst = Math.Max(worst,error);
            Check(error < 3, $"Pitch error {error:0.000} cents, MIDI {midi}, rate {rate}");
        }
    }
    Console.WriteLine($"  Worst pure-sine pitch error: {worst:0.000} cents (synthetic, not hardware accuracy)");
});
Test("Pitch detector handles guitar-like harmonics, decay and DC offset", () => {
    var detector = new PitchDetector(12000);
    foreach (int midi in new[]{33,36,38,40,45,50,55,59,64}) {
        double hz = TuningMath.Frequency(midi);
        var signal = Enumerable.Range(0,PitchDetector.FrameSize).Select(n=> {
            double phase = 2*Math.PI*hz*n/12000;
            return (float)(.15 + Math.Exp(-n/12000.0*.8)*(.2*Math.Sin(phase)+.1*Math.Sin(2*phase+.2)+.04*Math.Sin(3*phase+.5)));
        }).ToArray();
        var result = detector.Analyze(signal);
        Check(result.HasPitch && Math.Abs(1200*Math.Log2(result.Frequency/hz)) < 4, "Harmonic pitch for MIDI " + midi);
    }
});
Test("Pitch detector rejects silence, DC, weak input and aperiodic noise", () => {
    var detector = new PitchDetector(12000);
    Check(!detector.Analyze(new float[2048]).HasPitch,"Silence");
    Check(!detector.Analyze(Enumerable.Repeat(.2f,2048).ToArray()).HasPitch,"DC");
    Check(!detector.Analyze(TunerSignal(110,12000,.00001)).HasPitch,"Noise floor");
    var noise = new Random(734); var data = Enumerable.Range(0,2048).Select(_=>(float)(noise.NextDouble()*.2-.1)).ToArray();
    Check(!detector.Analyze(data).HasPitch,"Noise"); data[0]=float.NaN;
    Check(!detector.Analyze(data).HasPitch,"Invalid sample");
});
Test("Live dry tuner decimates capture rates and requires fresh data on re-enable", () => {
    foreach (int rate in new[]{44100,48000,96000}) {
        using var live = new LiveTuner(rate); live.SetEnabled(true); double hz = TuningMath.Frequency(36);
        for(int n=0;n<rate/2;n++) live.Push((float)(.2*Math.Sin(2*Math.PI*hz*n/rate)));
        Check(SpinWait.SpinUntil(()=>live.Reading?.Pitch.HasPitch==true,TimeSpan.FromSeconds(4)),"Live tuner timeout");
        Check(Math.Abs(1200*Math.Log2(live.Reading!.Pitch.Frequency/hz))<4,"Decimation pitch error");
        live.SetEnabled(false); Check(live.Reading==null,"Disabled tuner clears note");
        live.SetEnabled(true); for(int n=0;n<500;n++) live.Push(.1f);
        Thread.Sleep(30); Check(live.Reading==null,"Old frames must not reappear");
        Check(live.Error==null,"Analysis worker exception");
    }
});
Test("Capture tap and repeated pitch analysis allocate no hot-path memory", () => {
    using var live = new LiveTuner(48000); live.SetEnabled(true);
    for(int n=0;n<10000;n++) live.Push(.1f);
    long start = GC.GetAllocatedBytesForCurrentThread();
    for(int n=0;n<100000;n++) live.Push(.1f);
    Check(GC.GetAllocatedBytesForCurrentThread()==start,"Capture tap allocated");
    var detector = new PitchDetector(12000); var signal = TunerSignal(110,12000); detector.Analyze(signal);
    start=GC.GetAllocatedBytesForCurrentThread(); for(int n=0;n<30;n++) detector.Analyze(signal);
    Check(GC.GetAllocatedBytesForCurrentThread()==start,"Pitch analysis allocated");
});
Test("Tuner preferences persist separately from old timbre presets", () => {
    var store = new LocalStore(Path.Combine(scratch,"tuner-preferences")); var prefs = new TunerPreferences("drop-c",442,true);
    var tone = new Tone(GainDb:3,MasterDb:-20,Muted:false);
    store.Save(new(){LastTone=tone,Tuner=prefs,Presets=[new("Existing",tone)]});
    var restored=store.Load(); Check(restored.Tuner==prefs && restored.LastTone==tone && !restored.Presets[0].Tone.Muted,"Tuner must not bake temporary mute into tone");
    File.WriteAllText(Path.Combine(store.Root,"state.json"),"{\"Version\":1,\"LastTone\":{\"GainDb\":3,\"MasterDb\":-20},\"Presets\":[]}");
    Check(store.Load().Tuner==null && store.Load().LastTone.GainDb==3,"Legacy config");
});
Test("Chorus circular interpolation survives float rounding at the buffer boundary", () => {
    var type=typeof(StereoEffects).GetNestedType("DelayLine",System.Reflection.BindingFlags.NonPublic)!;
    var line=Activator.CreateInstance(type,new object[]{1924})!;
    var fields=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
    Array.Fill((float[])type.GetField("_samples",fields)!.GetValue(line)!, .25f);
    type.GetField("_position",fields)!.SetValue(line,720);
    float delay=720.00006103515625f;
    // This is the exact old failure: adding capacity in float rounds to 1924, not a legal index.
    float oldPosition=720-delay; oldPosition+=1924;
    Check(oldPosition==1924,"Fixture must reproduce the float rounding boundary");
    Near((float)type.GetMethod("Read")!.Invoke(line,new object[]{delay})!,.25f,0);
});
Test("Streaming FIR preserves pitch/amplitude and rejects downsampling aliases", () => {
    foreach (var rates in new[] { (44100,48000), (48000,44100), (96000,48000) }) {
        foreach (double frequency in new[] { 82.406889, 1000, 8000 }) {
            int inputAt = 0;
            var converter = new StreamingResampler(rates.Item1, rates.Item2, (out float l, out float r) => {
                l = (float)(.2 * Math.Sin(2 * Math.PI * frequency * inputAt++ / rates.Item1)); r = -l;
            });
            double worst = 0;
            for (int n = 0; n < rates.Item2 / 4; n++) {
                converter.Read(out float l, out float r);
                if (n > 200) worst = Math.Max(worst, Math.Abs(l - .2 * Math.Sin(2 * Math.PI * frequency * n / rates.Item2)));
                Near(r, -l, 1e-7);
            }
            Check(worst < .002, $"FIR {rates} {frequency} Hz error {worst}");
            Check(Math.Abs(inputAt - rates.Item1 / 4) < 70, "Frame ratio/phase continuity");
        }
    }
    int at = 0; double energy = 0;
    var down = new StreamingResampler(96000, 48000, (out float l, out float r) => { l = (float)Math.Sin(2*Math.PI*30000*at++/96000); r=l; });
    for (int n=0;n<12000;n++) { down.Read(out float l,out _); if(n>200) energy+=l*l; }
    Check(Math.Sqrt(energy/11799)<.001,"30 kHz must not alias into 48 kHz output");
});
Test("FIR conversion and gate processing allocate no steady-state memory", () => {
    var converter = new StreamingResampler(44100,48000,(out float l,out float r)=>{l=.1f;r=-.1f;},adaptive:true);
    var gate = new NoiseGate(48000); var settings = new NoiseGateSettings(true);
    var dry = new float[128]; var l = new float[128]; var r = new float[128];
    for(int n=0;n<1000;n++) converter.Read(out _,out _); gate.Process(dry,l,r,128,settings);
    long start = GC.GetAllocatedBytesForCurrentThread();
    for(int n=0;n<10000;n++) { converter.SetClockCorrection(.001); converter.Read(out _,out _); }
    for(int n=0;n<100;n++) gate.Process(dry,l,r,128,settings);
    Check(GC.GetAllocatedBytesForCurrentThread()==start,"Audio loop allocated");
});
Test("Buffer independent device clocks +/-1000 ppm stay bounded for 180 simulated seconds", () => {
    var problems=new List<string>();
    foreach (var rates in new[]{(44100,48000),(48000,44100),(48000,48000)}) foreach(double drift in new[]{-.001,.001}) {
        int inputRate=rates.Item1,outputRate=rates.Item2;
        var controls=new DspControls(Muted:true,AmpBypass:true,CabBypass:true,Gate:new(true));
        using var chain=new DspChain(null,null,48000,controls);
        int target=AudioBufferPlan.Create(inputRate,48000,outputRate,inputRate/100,outputRate/100,(int)Math.Ceiling(outputRate*.022),0).CaptureTargetFrames;
        var queue=new MonoQueue(target*8);
        var pipeline=new AudioPipeline(queue,chain,inputRate,48000,outputRate,target,controls);
        double captureRemainder=0;
        for(int tick=0;tick<18000;tick++) {
            captureRemainder+=inputRate*.01*(1+drift); int frames=(int)captureRemainder; captureRemainder-=frames;
            for(int n=0;n<frames;n++) queue.Push(.02f);
            pipeline.BeginRender(controls,outputRate/100);
            for(int n=0;n<outputRate/100;n++) { pipeline.Read(out float l,out float r); if(l!=0||r!=0) throw new Exception("Mute leak"); }
        }
        Console.WriteLine($"  {inputRate}->{outputRate} drift {drift*1e6:0} ppm: correction {pipeline.DriftPpm:0}, queue {queue.Count}, missing {pipeline.Underflows}, dropped {queue.Dropped}");
        if(!pipeline.Primed || pipeline.Underflows!=0 || queue.Dropped!=0)problems.Add($"{inputRate}/{outputRate} {drift}: starvation/overflow");
        if(Math.Abs(pipeline.DriftPpm-drift*1e6)>=250)problems.Add($"{inputRate}/{outputRate} {drift}: clock did not converge");
    }
    Check(problems.Count==0,string.Join("; ",problems));
});
Test("Startup waits for an entire render buffer including converter lookahead", () => {
    var controls=new DspControls(Muted:true,AmpBypass:true,CabBypass:true);
    using var chain=new DspChain(null,null,48000,controls);
    var queue=new MonoQueue(4096);
    var pipeline=new AudioPipeline(queue,chain,48000,48000,44100,864,controls);
    for(int n=0;n<960;n++) queue.Push(.1f);
    pipeline.BeginRender(controls,970); Check(!pipeline.Primed,"Premature startup");
    for(int n=0;n<970;n++) pipeline.Read(out _,out _);
    Check(queue.Count==960 && pipeline.Underflows==0,"Waiting must preserve captured frames");
    for(int n=0;n<480;n++) queue.Push(.1f);
    pipeline.BeginRender(controls,970); Check(pipeline.Primed,"Should have enough frames");
    for(int n=0;n<970;n++) pipeline.Read(out _,out _);
    Check(pipeline.Underflows==0,"Converter/block lookahead starved first buffer");
});
Test("Additional app reserve absorbs a delayed capture packet independently of driver periods", () => {
    long Simulate(int reserveMs) {
        var controls=new DspControls(Muted:true,AmpBypass:true,CabBypass:true);
        using var chain=new DspChain(null,null,48000,controls);
        int target=864+reserveMs*48; var q=new MonoQueue(target*8);
        var pipeline=new AudioPipeline(q,chain,48000,48000,48000,target,controls);
        int held=0;
        for(int tick=0;tick<500;tick++) {
            held+=480;
            if(tick!=150 && tick!=151) {for(int n=0;n<held;n++) q.Push(.02f);held=0;}
            pipeline.BeginRender(controls,480);
            for(int n=0;n<480;n++)pipeline.Read(out _,out _);
        }
        Check(q.Dropped==0,"Test overflow");return pipeline.Underflows;
    }
    long low=Simulate(0),reserved=Simulate(20);
    Console.WriteLine($"  20 ms capture scheduling delay: missing frames reserve 0 ms = {low}, reserve 20 ms = {reserved}");
    Check(low>0 && reserved==0,"App reserve did not protect against scheduling jitter");
});
Test("Native audio floating-point mode is thread-local and restored", () => {
    uint previous=NativeModel.BeginAudioThread();
    try {uint active=NativeModel.BeginAudioThread();Check((active&0x8040)==0x8040,"FTZ/DAZ not enabled");}
    finally{NativeModel.EndAudioThread(previous);}
    uint restored=NativeModel.BeginAudioThread();NativeModel.EndAudioThread(restored);
    Check(restored==previous,"Host floating-point state changed");
});
Test("Audio reserve persists and older configurations default to 10 ms", () => {
    var store=new LocalStore(Path.Combine(scratch,"audio-reserve"));
    var settings=new AudioSettings("input","output",1,256,20);
    store.Save(new(){LastAudio=settings});Check(store.Load().LastAudio==settings,"Reserve persistence");
    var old=JsonSerializer.Deserialize<AudioSettings>("{\"InputId\":\"i\",\"OutputId\":\"o\",\"InputChannel\":0,\"RequestedFrames\":-1}");
    Check(old?.SafetyBufferMs==10,"Legacy audio reserve migration");
});
Test("Noise gate closes quiet hum, opens on notes, holds, releases and bypasses exactly", () => {
    var gate=new NoiseGate(48000); var settings=new NoiseGateSettings(true,-50,100);
    var dry=new float[128]; var l=new float[128]; var r=new float[128];
    void Run(float level,int blocks) {
        for(int b=0;b<blocks;b++) { Array.Fill(dry,level); Array.Fill(l,.3f); Array.Fill(r,-.3f); gate.Process(dry,l,r,128,settings); }
    }
    Run(.0002f,500); Check(gate.ReductionDb>80,"Quiet hum not suppressed");
    Run(.1f,4); Check(gate.ReductionDb<.01f,"Note attack failed");
    Run(0,10); Check(gate.ReductionDb<.01f,"Hold chopped note");
    Run(0,400); Check(gate.ReductionDb>70,"Release failed");
    settings=settings with {Enabled=false}; Run(0,1);
    foreach(float sample in l) Near(sample,.3f,0); foreach(float sample in r) Near(sample,-.3f,0);
    Throws(()=>new NoiseGateSettings(true,float.NaN).Validate());
    Throws(()=>new NoiseGateSettings(true,-120).Validate());
});
Test("Gate stays independent of AMP/CAB bypass and preserves delay tails", () => {
    var controls=new DspControls(MasterDb:0,AmpBypass:true,CabBypass:true,Gate:new(true,-45,30),
        Effects:new(DelayEnabled:true,DelayTimeMs:350,DelayFeedback:0,DelayMix:.5f));
    using var chain=new DspChain(null,null,48000,controls);
    var x=new float[128];var l=new float[128];var r=new float[128]; bool tail=false;
    for(int b=0;b<230;b++) {
        Array.Fill(x,b==50?.1f:0); chain.Process(x,l,r,128,controls);
        if(b>160 && l.Any(v=>Math.Abs(v)>.001f)) tail=true;
    }
    Check(tail,"Gate cut delayed note after closing");
    Check(chain.GateReductionDb>60,"Gate ignored AMP/CAB bypass");
});
Test("Gate presets round-trip; legacy presets remain bypassed", () => {
    var store=new LocalStore(Path.Combine(scratch,"gate"));
    var tone=new Tone(Gate:new(true,-48,230));
    store.Save(new(){LastTone=tone,Presets=[new("Gate",tone)]});
    Check(store.Load().LastTone==tone && store.Load().Presets[0].Tone==tone,"Gate persistence");
    File.WriteAllText(Path.Combine(store.Root,"state.json"),"{\"Version\":1,\"LastTone\":{},\"Presets\":[]}");
    Check(store.Load().LastTone.Gate==null && !NoiseGateSettings.Default.Enabled,"Legacy gate must default off");
    Throws(()=>LocalStore.ValidateTone(tone with {Gate=new(true,-50,0)}));
});
if(args.Contains("--pack-profile")) {
    var assets=FactoryPack.Read(Path.Combine(root,"assets","factory"));
    var rows=new List<string>{"Model,Origin,MeanMs,P95Ms,MaxMs,DspBudgetPercent,Peak"};
    uint mode=NativeModel.BeginAudioThread();
    try {
        foreach(var asset in assets.Where(a=>a.Kind=="model")) {
            var controls=new DspControls(MasterDb:-24);
            using var chain=new DspChain(FactoryPack.Resolve(Path.Combine(root,"assets","factory"),asset),
                Path.Combine(root,"assets","factory","IRs","Jester Emerald 4x12 - Patch 1.wav"),48000,controls);
            var input=Enumerable.Range(0,128).Select(n=>(float)(.08*Math.Sin(2*Math.PI*110*n/48000)+.02*Math.Sin(2*Math.PI*330*n/48000))).ToArray();
            var l=new float[128];var r=new float[128];var times=new double[300];float peak=0;
            for(int n=0;n<100;n++)chain.Process(input,l,r,128,controls);
            for(int n=0;n<times.Length;n++) {
                long started=System.Diagnostics.Stopwatch.GetTimestamp();chain.Process(input,l,r,128,controls);
                times[n]=System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                for(int f=0;f<128;f++){Check(float.IsFinite(l[f])&&float.IsFinite(r[f]),"Invalid profile sample");peak=Math.Max(peak,Math.Abs(l[f]));}
            }
            Array.Sort(times);double mean=times.Average();double load=mean/(128.0/48)*100;
            string F(double n)=>n.ToString("F5",System.Globalization.CultureInfo.InvariantCulture);
            rows.Add($"\"{asset.Name}\",{asset.OriginType},{F(mean)},{F(times[285])},{F(times[^1])},{F(load)},{F(peak)}");
            Console.WriteLine($"  {asset.Name}: {mean:F3} ms / 128 frames; {load:F1}% do orçamento DSP; peak {peak:F4}");
        }
    } finally {NativeModel.EndAudioThread(mode);}
    File.WriteAllLines(Path.Combine(root,"validation","v0.17-model-cost.csv"),rows);
    Console.WriteLine($"PROFILE: all {assets.Count(a=>a.Kind=="model")} models finite; synthetic offline workload, not measured audio latency.");return 0;
}
BufferChecks.Register((name,body)=>Test(name,body),root);
CatalogChecks.Run((name,body)=>Test("Catalog "+name,body,pack:true),root,scratch);
if (args.Contains("--devices")) Test("WASAPI endpoint enumeration (no streams started)", () => {
    foreach (var flow in new[] { DataFlow.Capture, DataFlow.Render }) {
        var devices = WasapiEngine.Devices(flow); Console.WriteLine($"  {flow}: {devices.Count} endpoints");
        foreach (var d in devices) Console.WriteLine("  " + d+"; interface="+d.InterfaceName+"; "+DeviceRouting.PeriodDescription(d)+"; container="+d.ContainerId);
    }
}, hardware:true);
if (args.Contains("--audio-smoke")) Test("Muted WASAPI duplex + second shared capture/render, restart x3", () => {
    var inputMatch = Environment.GetEnvironmentVariable("GUITARDSP_TEST_INPUT") ?? throw new Exception("Set GUITARDSP_TEST_INPUT to an endpoint name fragment");
    var outputMatch = Environment.GetEnvironmentVariable("GUITARDSP_TEST_OUTPUT") ?? throw new Exception("Set GUITARDSP_TEST_OUTPUT to an endpoint name fragment");
    var input = WasapiEngine.Devices(DataFlow.Capture).First(d => d.Name.Contains(inputMatch, StringComparison.OrdinalIgnoreCase));
    var output = WasapiEngine.Devices(DataFlow.Render).First(d => d.Name.Contains(outputMatch, StringComparison.OrdinalIgnoreCase));
    Console.WriteLine($"  Muted streams: {input.Name} -> {output.Name}");
    foreach (int request in new[] { 0, 128, -1 }) {
        var engine = new WasapiEngine(useEventWakeups: request != 128);
        engine.SetTunerEnabled(true);
        try {
            string? heavyModel=Environment.GetEnvironmentVariable("GUITARDSP_TEST_MODEL");
            bool withPedals=Environment.GetEnvironmentVariable("GUITARDSP_TEST_PEDALS")=="1";
            float pitchMix=Environment.GetEnvironmentVariable("GUITARDSP_TEST_PARTIAL_MIX")=="1"?.5f:1;
            string pitchMode=Environment.GetEnvironmentVariable("GUITARDSP_TEST_PITCH_MODE") ?? "all";
            bool otherEffects=Environment.GetEnvironmentVariable("GUITARDSP_TEST_OTHER_FX")!="0";
            bool liveResponse=Environment.GetEnvironmentVariable("GUITARDSP_TEST_LIVE_RESPONSE")=="1";
            bool up=withPedals && pitchMode is "all" or "up",drop=withPedals && pitchMode is "all" or "drop",tuning=withPedals && pitchMode is "all" or "tuning";
            int testReserve=int.TryParse(Environment.GetEnvironmentVariable("GUITARDSP_TEST_RESERVE"),out var reserve)?reserve:20;
            int testChannel=int.TryParse(Environment.GetEnvironmentVariable("GUITARDSP_TEST_CHANNEL"),out var channel)?channel:0;
            var report = engine.StartAsync(new(input.Id, output.Id, testChannel, request,testReserve,liveResponse),
                heavyModel==null?Path.Combine(root, "vendor", "NeuralAmpModelerCore", "example_models", "lstm.nam"):Path.Combine(root,"assets","factory","Models",heavyModel),
                heavyModel==null?Path.Combine(root, "assets", "GuitarDSP-Cab-Demo.wav"):Path.Combine(root,"assets","factory","IRs","Jester Brutal 4x12 - Blend 6.wav"), new(Muted: true,GainDb:heavyModel==null?0:33,
                    Gate: new(heavyModel==null && otherEffects), Effects: new(ChorusEnabled: otherEffects, DelayEnabled: otherEffects, ReverbEnabled: otherEffects),
                    Amp: new(BassDb: 3, MidDb: -2, TrebleDb: 2, PresenceDb: 1, DepthDb: 2, VolumeDb: -3),
                    Pedals:withPedals?new(new(up,12,Mix:pitchMix),new(otherEffects),new(otherEffects),new(otherEffects,TremoloEnabled:otherEffects),Wah:new(otherEffects),Drop:new(drop,-12,Mix:pitchMix),Tuning:new(tuning)):null,PitchActive:up,WahActive:withPedals,DropActive:drop))
                .WaitAsync(TimeSpan.FromSeconds(20)).GetAwaiter().GetResult();
            using var enumerator = new MMDeviceEnumerator();
            using var inDevice = enumerator.GetDevice(input.Id); using var outDevice = enumerator.GetDevice(output.Id);
            using var formatClient = outDevice.CreateAudioClient();
            var recorder = new WasapiRecorderBuilder().WithDevice(inDevice).WithSharedMode().WithLowLatency().Build();
            var player = new WasapiPlayerBuilder().WithDevice(outDevice).WithSharedMode().WithLowLatency().Build();
            long observedBytes = 0;
            int gc0=GC.CollectionCount(0),gc1=GC.CollectionCount(1),gc2=GC.CollectionCount(2);
            recorder.DataAvailable += (ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long pos, long qpc) => Interlocked.Add(ref observedBytes, buffer.Length);
            try {
                recorder.StartRecording(); player.Init(new ZeroSource(formatClient.MixFormat)); player.Play();
                int seconds = int.TryParse(Environment.GetEnvironmentVariable("GUITARDSP_TEST_SECONDS"),out var duration) ? Math.Clamp(duration,3,120) : 5;
                for(int second=0;second<seconds;second++) {
                    Thread.Sleep(1000); Check(engine.FatalError==null,engine.FatalError??"engine");
                }
                Check(engine.FatalError == null, engine.FatalError ?? "engine");
                var stats = engine.GetStats(); Check(stats.WorstDspMs > 0 && stats.OutputPeak == 0, "DSP running with zero output");
                Check(Interlocked.Read(ref observedBytes) > 0, "Second capture received buffers");
                if (heavyModel != null) Check(stats.DroppedFrames == 0 && stats.UnderflowFrames == 0,
                    $"Heavy-model test lost frames: missing {stats.UnderflowFrames}, dropped {stats.DroppedFrames}");
                Console.WriteLine($"  Request {request}: input {report.Input.Mode}, period {report.Input.PeriodFrames}, buffer {report.Input.BufferFrames}; output {report.Output.Mode}, period {report.Output.PeriodFrames}, buffer {report.Output.BufferFrames}");
                Console.WriteLine($"  Fallback: IN {report.Input.FallbackReason ?? "none"}; OUT {report.Output.FallbackReason ?? "none"}");
                Console.WriteLine($"  Rates: {report.InputSampleRate} -> DSP {report.SampleRate} -> {report.OutputSampleRate}; duration {seconds}s; events {request!=128}");
                Console.WriteLine($"  Stats: underflow {stats.UnderflowFrames}, dropped {stats.DroppedFrames}, discontinuities {stats.Discontinuities}; secondary capture bytes {observedBytes}; timer polls {stats.TimerPolls}");
                if(withPedals) Check(stats.RecentDspMs>0 && stats.PitchWindowSamples==((up || drop || tuning)?PitchRack.ReportedBufferingSamples(report.SampleRate,tuning,liveResponse:liveResponse):0) && stats.ActiveEffects==(otherEffects?(heavyModel==null?11:10):2)+(up?1:0)+(drop?1:0)+(tuning?1:0),"New telemetry invalid");
                Console.WriteLine($"  Recent DSP {stats.RecentDspMs:F3} ms; enabled modules {stats.ActiveEffects}; pitch buffering reference {stats.PitchWindowSamples} samples (not physical latency)");
                Console.WriteLine($"  New pedals active: {withPedals}; pitch mode {pitchMode}; other FX {otherEffects}; CAB final (fixed)");
                Console.WriteLine($"  Model {heavyModel??"LSTM fixture"}; channel {testChannel+1}; reserve {report.SafetyBufferMs} ms; DSP load {stats.DspLoadPercent:F1}%; worst block {stats.WorstDspMs:F3} ms; clock correction {stats.DriftPpm:F0} ppm; captured {stats.CapturedFrames}; rendered {stats.RenderedFrames}");
                Console.WriteLine($"  Wet queue {stats.WetQueuedFrames} / target {stats.WetTargetFrames}; combined application inventory target {report.CaptureTargetFrames+stats.WetTargetFrames*(double)report.InputSampleRate/report.OutputSampleRate:F1} input frames");
                Console.WriteLine($"  Queue targets IN {report.CaptureTargetFrames}; OUT initial/current {report.RenderTargetFrames}/{stats.RenderTargetFrames}; current padding {stats.OutputPaddingFrames}; output empty {stats.RenderStarvations}; capture waits {stats.CaptureWaits}; protection increases {stats.ProtectionIncreases}");
                Console.WriteLine($"  Scheduling {report.SchedulingNote}; worst service {stats.WorstServiceMs:F3} ms; render packet {stats.WorstRenderMs:F3} ms; first empty {stats.FirstRenderStarvationMs:F3} ms; GC delta {GC.CollectionCount(0)-gc0}/{GC.CollectionCount(1)-gc1}/{GC.CollectionCount(2)-gc2}");
                Check(stats.RenderStarvations==0,"Render queue emptied after priming");
                if(request==128) Check(stats.TimerPolls>0,"Timer-only fallback was not exercised");
            } finally {
                player.DisposeAsync().AsTask().GetAwaiter().GetResult();
                recorder.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        } finally { engine.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
    }
}, hardware:true);
if(args.Contains("--perf-only")) Test("Factory NAM/IR throughput and synthetic output comparison",()=>{
    string referenceDir=Path.Combine(root,"artifacts","performance-reference"); Directory.CreateDirectory(referenceDir);
    string model=Path.Combine(root,"assets","factory","Models","Marshall JCM2000 crunch - Tim R.nam");
    string ir=Path.Combine(root,"assets","factory","IRs","Jester Brutal 4x12 - Blend 6.wav");
    const int frames=48000*5,blocks=frames/128;
    var signal=Enumerable.Range(0,frames).Select(n=>(float)(.04*Math.Sin(2*Math.PI*110*n/48000)+.01*Math.Sin(2*Math.PI*330*n/48000))).ToArray();
    foreach(var scenario in new[]{("drive-ir",(string?)null,ir),("marshall",model,(string?)null),("marshall-ir",model,ir)}) {
        var controls=new DspControls(GainDb:12,MasterDb:-18,Amp:new(BassDb:2.5f,MidDb:-2.5f,TrebleDb:3.5f,PresenceDb:1.5f,DepthDb:2.5f));
        using var chain=new DspChain(scenario.Item2,scenario.Item3,48000,controls);
        var x=new float[128];var l=new float[128];var r=new float[128];
        for(int n=0;n<100;n++) chain.Process(x,l,r,128,controls);
        var times=new double[blocks];var output=new float[blocks*256];
        for(int b=0;b<blocks;b++) {
            Array.Copy(signal,b*128,x,0,128);long started=System.Diagnostics.Stopwatch.GetTimestamp();
            chain.Process(x,l,r,128,controls);times[b]=System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            for(int n=0;n<128;n++){output[b*256+n*2]=l[n];output[b*256+n*2+1]=r[n];}
        }
        Check(output.All(float.IsFinite),"Nonfinite benchmark audio");
        var sorted=times.Order().ToArray();
        Console.WriteLine($"  {scenario.Item1}: avg {times.Average():F4} ms, p95 {sorted[(int)(blocks*.95)]:F4}, p99 {sorted[(int)(blocks*.99)]:F4}, max {times.Max():F4}; DSP load {times.Sum()/(blocks*128.0/48000*1000)*100:F1}%");
        string file=Path.Combine(referenceDir,scenario.Item1+".bin");
        if(args.Contains("--write-reference")) {using var writer=new BinaryWriter(File.Create(file));foreach(float v in output)writer.Write(v);}
        else if(File.Exists(file)) {
            using var reader=new BinaryReader(File.OpenRead(file));double worst=0,error=0,power=0;
            foreach(float v in output){float reference=reader.ReadSingle();double difference=v-reference;worst=Math.Max(worst,Math.Abs(difference));error+=difference*difference;power+=reference*reference;}
            double relative=Math.Sqrt(error/Math.Max(power,1e-30));
            Console.WriteLine($"  Reference comparison {scenario.Item1}: max error {worst:G5}; relative RMS error {relative:G5}");
            Check(worst<.0002 && relative<.001,"Optimization changed synthetic output beyond tolerance");
        }
    }
},performance:true);
PedalChecks.Run((name,body)=>Test("Pedal "+name,body),root,scratch);
WahChecks.RunTests((name,body)=>Test("Pedal "+name,body),scratch);
DropChecks.Run((name,body)=>Test("Pedal "+name,body),scratch);
DuplexChecks.Run((name,body)=>Test("Buffer Duplex "+name,body));
PitchRackChecks.Run((name,body)=>Test("Pedal "+name,body));
TuningResponseChecks.Run((name,body)=>Test("Pedal "+name,body),scratch);
LiveResponseChecks.Run((name,body)=>Test(name,body),scratch);
PresetNavigationChecks.Run((name,body)=>Test(name,body),scratch);
PresetFilterChecks.Run((name,body)=>Test(name,body),root,scratch);
ToneBrowserChecks.Run((name,body)=>Test(name,body),root,scratch);
LooperChecks.Run((name,body)=>Test(name,body),scratch);
if(args.Contains("--drop-perf")) DropChecks.Performance((name,body)=>Test("Pedal "+name,body,performance:true),root);
if(args.Contains("--pedal-perf")) PedalChecks.Performance((name,body)=>Test("Pedal "+name,body,performance:true),root);
Console.WriteLine($"RESULT: {passed} passed, {failed} failed. Fixtures: {scratch}");
return failed == 0 ? 0 : 1;

sealed class ZeroSource(WaveFormat format) : IWaveProvider
{
    public WaveFormat WaveFormat => format;
    public int Read(Span<byte> buffer) { buffer.Clear(); return buffer.Length; }
}
