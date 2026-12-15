using GuitarDsp.Core.Audio;

namespace GuitarDsp.Core.Dsp;

public sealed class DspChain : IDisposable
{
    public const int BlockSize = 128;
    public const int TuningWindowSize=4096;
    private readonly NativeModel? _amp, _cab, _cabSecond;
    private readonly PitchPedal _pitch, _drop, _tuning;
    private DigitalTuningSettings? _tuningSettings;
    private int _tuningSemitones;
    private readonly WahPedal _wah;
    private readonly FilterLab _filter;
    private readonly PedalCompressor _compressor;
    private readonly StudioModulation _modulation;
    private readonly float[] _pedal = new float[BlockSize], _shifted = new float[BlockSize], _unused = new float[BlockSize];
    private readonly StereoEffects _effects;
    private readonly ToneStack _tone;
    private readonly BasicDrive _basicDrive;
    private readonly NoiseGate _gate;
    private readonly float[] _driven = new float[BlockSize], _ampL = new float[BlockSize], _ampR = new float[BlockSize];
    private readonly float[] _cabL = new float[BlockSize], _cabR = new float[BlockSize];
    private readonly float _smooth;
    private float _gain = 1, _master, _fade, _ampVolume;
    private readonly float _fadeStep;
    public string ModelNote { get; }
    public long Clipped { get; private set; }
    public float GateReductionDb => _gate.ReductionDb;
    public int ActiveEffects { get; private set; }
    // Analysis-window reference only; not a measured end-to-end delay.
    public int PitchWindowSamples => (_pitch.WetActive?_pitch.AnalysisSize:0)+(_drop.WetActive?_drop.AnalysisSize:0)+(_tuning.WetActive?_tuning.AnalysisSize:0);

    public DspChain(string? modelPath, string? irPath, int sampleRate, DspControls controls)
    {
        var ampSettings = controls.Amp ?? AmpSettings.Default;
        ampSettings.Validate();
        controls.Gate?.Validate();
        controls.Pedals?.Validate();
        var pedals = controls.Pedals ?? PedalSettings.Default;
        _pitch = new(sampleRate); _drop = new(sampleRate); _tuning = new(sampleRate,TuningWindowSize);
        _compressor = new(sampleRate); _filter = new(sampleRate, pedals.Filter ?? FilterSettings.Default);
        _modulation = new(sampleRate);
        _wah = new(sampleRate,pedals.Wah);
        _gate = new(sampleRate);
        _tone = new(sampleRate, ampSettings);
        _basicDrive = new(sampleRate, ampSettings);
        _ampVolume = controls.AmpBypass ? 1 : MathF.Pow(10, ampSettings.VolumeDb / 20);
        _effects = new(sampleRate, controls.Effects ?? EffectSettings.Default);
        _smooth = 1 - MathF.Exp(-1f / (.01f * sampleRate));
        _fadeStep = 1f / (.02f * sampleRate);
        _gain = MathF.Pow(10, controls.GainDb / 20); _master = MathF.Pow(10, controls.MasterDb / 20);
        try {
            if (modelPath != null) _amp = NativeModel.Open(modelPath, sampleRate, BlockSize, false);
            if (irPath != null) {
                _cab = NativeModel.Open(irPath, sampleRate, BlockSize, true);
                _cabSecond = NativeModel.Open(irPath, sampleRate, BlockSize, true);
            }
            ModelNote = _amp == null ? "Drive básico · saturação algorítmica" : _amp.ExpectedRate <= 0
                ? $"NAM sem sample_rate: usando {sampleRate} Hz; taxa de treino desconhecida."
                : $"NAM · taxa de treino {_amp.ExpectedRate:0} Hz";
        } catch { Dispose(); throw; }
    }

    public void Process(float[] input, float[] left, float[] right, int count, DspControls controls)
    {
        if (count < 0 || count > BlockSize) throw new ArgumentOutOfRangeException(nameof(count));
        var pedals = controls.Pedals ?? PedalSettings.Default;
        ActiveEffects = DspActivity.CountEnabled(controls,_cab!=null);
        var tuning=pedals.Tuning ?? DigitalTuningSettings.Default;
        if(!ReferenceEquals(tuning,_tuningSettings)) { _tuningSemitones=tuning.Semitones;_tuningSettings=tuning; }
        Array.Copy(input, _pedal, count);
        _compressor.Process(_pedal, count, pedals.Compressor ?? CompressorSettings.Default);
        _tuning.Process(_pedal,_shifted,count,tuning.Enabled,_tuningSemitones,40,40,1,true);
        _pitch.Process(_shifted, _pedal, count, pedals.Pitch ?? PitchSettings.Default, controls.PitchActive);
        _drop.Process(_pedal,_shifted,count,pedals.Drop ?? PitchSettings.DropDefault,controls.DropActive);
        _wah.Process(_shifted,count,pedals.Wah ?? WahSettings.Default,controls.WahActive);
        _filter.Process(_shifted, count, pedals.Filter ?? FilterSettings.Default);
        var targetGain = MathF.Pow(10, Math.Clamp(controls.GainDb, -24, 36) / 20);
        var targetMaster = MathF.Pow(10, Math.Clamp(controls.MasterDb, -60, 6) / 20);
        for (int n = 0; n < count; n++) {
            _gain += _smooth * (targetGain - _gain); _driven[n] = _shifted[n] * _gain;
        }
        // Keep model histories warm while bypassed. No loading or Reset in the audio loop.
        if (_amp != null) _amp.Process(_driven, _ampL, _ampR, count);
        else _basicDrive.Process(_driven, _ampL, count, controls.Amp ?? AmpSettings.Default);
        var ampSettings = controls.Amp ?? AmpSettings.Default;
        _tone.Process(_ampL, count, ampSettings, controls.AmpBypass);
        float volumeTarget = MathF.Pow(10, ampSettings.VolumeDb / 20);
        for (int n = 0; n < count; n++) {
            _ampVolume += _smooth * (volumeTarget - _ampVolume);
            _ampL[n] *= _ampVolume;
        }
        if (controls.AmpBypass) Array.Copy(_driven, _ampL, count);
        for (int n = 0; n < count; n++) {
            left[n] = _ampL[n];
            right[n] = _ampL[n];
        }
        _gate.Process(input, left, right, count, controls.Gate ?? NoiseGateSettings.Default);
        _modulation.Process(left, right, count, pedals.Modulation ?? ModulationSettings.Default);
        _effects.Process(left, right, count, controls.Effects ?? EffectSettings.Default);
        if (_cab != null && _cabSecond != null) {
            // Diagonal stereo convolution: IR L on L, IR R on R; never sum stereo FX to mono.
            _cab.Process(left, _cabL, _unused, count);
            _cabSecond.Process(right, _unused, _cabR, count);
            if (!controls.CabBypass) { Array.Copy(_cabL, left, count); Array.Copy(_cabR, right, count); }
        }
        for (int n = 0; n < count; n++) {
            _master += _smooth * (targetMaster - _master); _fade = Math.Min(1, _fade + _fadeStep);
            var l = left[n] * _master * _fade;
            var r = right[n] * _master * _fade;
            if (!float.IsFinite(l) || !float.IsFinite(r)) throw new InvalidDataException("Modelo produziu áudio não finito.");
            if (Math.Abs(l) > .98f || Math.Abs(r) > .98f) Clipped++;
            left[n] = controls.Muted ? 0 : Math.Clamp(l, -.98f, .98f);
            right[n] = controls.Muted ? 0 : Math.Clamp(r, -.98f, .98f);
        }
    }
    public void Dispose() { _cabSecond?.Dispose(); _cab?.Dispose(); _amp?.Dispose(); }
}
