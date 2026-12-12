using GuitarDsp.Core.Audio;

namespace GuitarDsp.Core.Dsp;

public sealed class DspChain : IDisposable
{
    public const int BlockSize = 128;
    private readonly NativeModel? _amp, _cab;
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

    public DspChain(string? modelPath, string? irPath, int sampleRate, DspControls controls)
    {
        var ampSettings = controls.Amp ?? AmpSettings.Default;
        ampSettings.Validate();
        controls.Gate?.Validate();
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
            if (irPath != null) _cab = NativeModel.Open(irPath, sampleRate, BlockSize, true);
            ModelNote = _amp == null ? "Drive básico · saturação algorítmica" : _amp.ExpectedRate <= 0
                ? $"NAM sem sample_rate: usando {sampleRate} Hz; taxa de treino desconhecida."
                : $"NAM · taxa de treino {_amp.ExpectedRate:0} Hz";
        } catch { Dispose(); throw; }
    }

    public void Process(float[] input, float[] left, float[] right, int count, DspControls controls)
    {
        if (count < 0 || count > BlockSize) throw new ArgumentOutOfRangeException(nameof(count));
        var targetGain = MathF.Pow(10, Math.Clamp(controls.GainDb, -24, 36) / 20);
        var targetMaster = MathF.Pow(10, Math.Clamp(controls.MasterDb, -60, 6) / 20);
        for (int n = 0; n < count; n++) {
            _gain += _smooth * (targetGain - _gain); _driven[n] = input[n] * _gain;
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
        if (_cab != null) _cab.Process(_ampL, _cabL, _cabR, count);
        for (int n = 0; n < count; n++) {
            left[n] = _cab == null || controls.CabBypass ? _ampL[n] : _cabL[n];
            right[n] = _cab == null || controls.CabBypass ? _ampL[n] : _cabR[n];
        }
        _gate.Process(input, left, right, count, controls.Gate ?? NoiseGateSettings.Default);
        _effects.Process(left, right, count, controls.Effects ?? EffectSettings.Default);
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
    public void Dispose() { _cab?.Dispose(); _amp?.Dispose(); }
}
