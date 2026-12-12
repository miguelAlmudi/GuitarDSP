namespace GuitarDsp.Core.Dsp;

// Original, small DSP algorithms. All storage is allocated before streaming.
// Dry audio is never block-delayed. Wet paths use sample delay lines.
public sealed class StereoEffects
{
    private readonly int _rate;
    private readonly DelayLine _chorusL, _chorusR, _delayL, _delayR;
    private readonly Room _roomL, _roomR;
    private readonly float _smooth;
    private float _chorusMix, _delayMix, _reverbMix, _delaySamples, _feedback, _chorusDepth, _chorusRate;
    private double _phase;

    public StereoEffects(int sampleRate, EffectSettings settings)
    {
        settings.Validate();
        if (sampleRate is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        _rate = sampleRate; _smooth = 1 - MathF.Exp(-1f / (.02f * sampleRate));
        _chorusL = new((int)(sampleRate * .04) + 4); _chorusR = new((int)(sampleRate * .04) + 4);
        _delayL = new((int)(sampleRate * 1.21) + 4); _delayR = new((int)(sampleRate * 1.21) + 4);
        _roomL = new(sampleRate, 0); _roomR = new(sampleRate, .61);
        _chorusMix = settings.ChorusEnabled ? settings.ChorusMix : 0;
        _delayMix = settings.DelayEnabled ? settings.DelayMix : 0;
        _reverbMix = settings.ReverbEnabled ? settings.ReverbMix : 0;
        _delaySamples = settings.DelayTimeMs * sampleRate / 1000;
        _feedback = settings.DelayFeedback; _chorusDepth = settings.ChorusDepthMs;
        _chorusRate = settings.ChorusRateHz;
    }

    public void Process(float[] left, float[] right, int count, EffectSettings settings)
    {
        if (count < 0 || count > left.Length || count > right.Length) throw new ArgumentOutOfRangeException(nameof(count));
        // No allocation or validation exceptions on the hot path. UI/storage validate controls.
        float cm = settings.ChorusEnabled ? Math.Clamp(settings.ChorusMix, 0, .7f) : 0;
        float dm = settings.DelayEnabled ? Math.Clamp(settings.DelayMix, 0, .7f) : 0;
        float rm = settings.ReverbEnabled ? Math.Clamp(settings.ReverbMix, 0, .7f) : 0;
        float delayTarget = Math.Clamp(settings.DelayTimeMs, 40, 1200) * _rate / 1000;
        _roomL.SetDecay(settings.ReverbDecaySeconds); _roomR.SetDecay(settings.ReverbDecaySeconds);
        for (int n = 0; n < count; n++) {
            Smooth(ref _chorusMix, cm); Smooth(ref _delayMix, dm); Smooth(ref _reverbMix, rm);
            Smooth(ref _delaySamples, delayTarget); Smooth(ref _feedback, Math.Clamp(settings.DelayFeedback, 0, .85f));
            Smooth(ref _chorusDepth, Math.Clamp(settings.ChorusDepthMs, .1f, 8));
            Smooth(ref _chorusRate, Math.Clamp(settings.ChorusRateHz, .1f, 5));
            float l = left[n], r = right[n];
            float cl = _chorusL.Read((15 + _chorusDepth * (float)Math.Sin(_phase)) * _rate / 1000);
            float cr = _chorusR.Read((15 + _chorusDepth * (float)Math.Sin(_phase + Math.PI / 2)) * _rate / 1000);
            _chorusL.Push(l); _chorusR.Push(r);
            _phase += 2 * Math.PI * _chorusRate / _rate; if (_phase >= 2 * Math.PI) _phase -= 2 * Math.PI;
            l = Mix(l, cl, _chorusMix); r = Mix(r, cr, _chorusMix);
            float dl = _delayL.Read(_delaySamples), dr = _delayR.Read(_delaySamples);
            _delayL.Push(l + _feedback * dl); _delayR.Push(r + _feedback * dr);
            l = Mix(l, dl, _delayMix); r = Mix(r, dr, _delayMix);
            float rl = _roomL.Tick(l), rr = _roomR.Tick(r);
            left[n] = Mix(l, rl, _reverbMix); right[n] = Mix(r, rr, _reverbMix);
        }
    }
    private void Smooth(ref float current, float target)
    {
        current += _smooth * (target - current);
        if (Math.Abs(current - target) < 1e-6f) current = target;
    }
    private static float Mix(float dry, float wet, float amount) => amount == 0 ? dry : dry + amount * (wet - dry);
    private static float Bound(float sample) => Math.Abs(sample) < 1e-20f ? 0 : Math.Clamp(sample, -8, 8);

    private sealed class DelayLine(int capacity)
    {
        private readonly float[] _samples = new float[capacity];
        private int _position;
        public float Read(float delay)
        {
            // A tiny negative float plus a large capacity can round UP to capacity.
            // That made the chorus throw even while bypassed (histories stay warm).
            // Preserve the fractional index in double through circular wrapping.
            double position = _position - (double)Math.Clamp(delay, 1, _samples.Length - 2);
            if (position < 0) position += _samples.Length;
            int index = (int)position; float fraction = (float)(position - index);
            float a = _samples[index], b = _samples[(index + 1) % _samples.Length];
            return a + fraction * (b - a);
        }
        public void Push(float sample) { _samples[_position] = Bound(sample); if (++_position == _samples.Length) _position = 0; }
    }
    private sealed class Comb
    {
        private readonly float[] _buffer;
        private int _position;
        private float _damped, _feedback;
        private readonly double _delaySeconds;
        public Comb(int rate, double ms) { _buffer = new float[Math.Max(1, (int)Math.Round(rate * ms / 1000))]; _delaySeconds = (double)_buffer.Length / rate; }
        public void SetDecay(float seconds) => _feedback = (float)Math.Pow(.001, _delaySeconds / Math.Clamp(seconds, .3f, 6));
        public float Tick(float sample)
        {
            float delayed = _buffer[_position]; _damped = Bound(.65f * delayed + .35f * _damped);
            _buffer[_position] = Bound(sample + _feedback * _damped);
            if (++_position == _buffer.Length) _position = 0;
            return delayed;
        }
    }
    private sealed class AllPass(int length)
    {
        private readonly float[] _buffer = new float[length]; private int _position;
        public float Tick(float input)
        {
            float output = _buffer[_position] - .5f * input;
            _buffer[_position] = Bound(input + .5f * output);
            if (++_position == _buffer.Length) _position = 0;
            return output;
        }
    }
    private sealed class Room
    {
        private readonly Comb[] _combs;
        private readonly AllPass _first, _second;
        public Room(int rate, double spread)
        {
            _combs = new[] { 29.7, 37.1, 41.1, 43.7 }.Select(ms => new Comb(rate, ms + spread)).ToArray();
            _first = new(Math.Max(1, (int)((5 + spread) * rate / 1000)));
            _second = new(Math.Max(1, (int)((1.7 + spread) * rate / 1000)));
        }
        public void SetDecay(float seconds) { foreach (var comb in _combs) comb.SetDecay(seconds); }
        public float Tick(float input)
        {
            float sum = 0; foreach (var comb in _combs) sum += comb.Tick(input * .5f);
            return _second.Tick(_first.Tick(sum * .25f));
        }
    }
}
