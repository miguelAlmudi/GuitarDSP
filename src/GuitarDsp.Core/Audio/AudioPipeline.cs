using System.Diagnostics;
using GuitarDsp.Core.Dsp;

namespace GuitarDsp.Core.Audio;

/// <summary>Capture clock -> model clock -> playback clock, including independent device drift.</summary>
public sealed class AudioPipeline
{
    private readonly DspChain _chain;
    private readonly IMonoSource _queue;
    private readonly StreamingResampler _input, _output;
    private readonly float[] _block = new float[DspChain.BlockSize], _left = new float[DspChain.BlockSize], _right = new float[DspChain.BlockSize];
    private DspControls _controls;
    private readonly double _inputPerDsp;
    private readonly int _target;
    private readonly int _dspRate;
    private readonly int _inputRate, _outputRate;
    private double _totalDspMs;
    private long _processedFrames;
    private int _offset = DspChain.BlockSize;
    private double _correction, _filteredError, _clockIntegral;
    public bool Primed { get; private set; }
    public long Underflows { get; private set; }
    public double WorstDspMs { get; private set; }
    public double RecentDspMs { get; private set; }
    public double BufferedInputFrames=>(DspChain.BlockSize-_offset)*_inputPerDsp;
    public double DriftPpm => _correction * 1e6;
    public double DspLoadPercent => _processedFrames == 0 ? 0 : _totalDspMs * _dspRate / (_processedFrames * 10.0);

    public AudioPipeline(IMonoSource queue, DspChain chain, int inputRate, int dspRate, int outputRate,
        int targetInputFrames, DspControls controls)
    {
        _queue = queue; _chain = chain; _controls = controls;
        _dspRate = dspRate;
        _inputRate = inputRate; _outputRate = outputRate;
        _inputPerDsp = (double)inputRate / dspRate;
        _target = Math.Max(128, targetInputFrames);
        _input = new(inputRate, dspRate, ReadCapture, adaptive: true);
        _output = new(dspRate, outputRate, ReadDsp);
    }

    public int RequiredCaptureFrames(int outputFrames)
    {
        int dspNeeded = Math.Max(0, _output.RequiredSourceFrames(outputFrames) - (DspChain.BlockSize - _offset));
        int blocks = checked((dspNeeded + DspChain.BlockSize - 1) / DspChain.BlockSize);
        return _input.RequiredSourceFrames(checked(blocks * DspChain.BlockSize));
    }

    // False after priming means "wait for capture", not "consume zero samples".
    public bool BeginRender(DspControls controls, int outputFrames = 0, bool updateClock = true, int clockFrames = 0, double queuedInputEquivalent = 0, double? clockErrorOverride = null)
    {
        _controls = controls;
        if (!Primed) {
            // The first render buffer can be larger than a device period. Include FIR lookahead
            // and rounding to complete DSP blocks before allowing the initial pull.
            Primed = _queue.Count >= Math.Max(_target, RequiredCaptureFrames(outputFrames));
            return Primed;
        }
        if (!updateClock) return _queue.Count >= RequiredCaptureFrames(outputFrames);
        // Inventory includes the unconsumed DSP block. Smooth packet-sized queue fluctuations.
        double error = clockErrorOverride ?? (_queue.Count + BufferedInputFrames + queuedInputEquivalent - _target);
        double seconds = Math.Clamp((double)(clockFrames > 0 ? clockFrames : outputFrames) / _outputRate, .0001, .1);
        double filtered = _filteredError + (1 - Math.Exp(-seconds / .25)) * (error - _filteredError);
        // PI removes the permanent queue deficit of proportional-only tracking on a slow
        // capture clock. Gains use seconds, so packet size/service cadence do not change them.
        double errorSeconds = filtered / _inputRate;
        double integral = Math.Clamp(_clockIntegral + .2 * errorSeconds * seconds, -.002, .002);
        double raw = 1.2 * errorSeconds + integral;
        // Do not accumulate startup/packet overshoot while the rate actuator is saturated.
        if (Math.Abs(raw) > .002 && Math.Sign(errorSeconds) == Math.Sign(raw)) integral = _clockIntegral;
        double desired = Math.Clamp(1.2 * errorSeconds + integral, -.002, .002);
        double correction = _correction + (1 - Math.Exp(-seconds / .1)) * (desired - _correction);
        _input.SetClockCorrection(correction);
        if (_queue.Count < RequiredCaptureFrames(outputFrames)) {
            _input.SetClockCorrection(_correction); return false;
        }
        // A deferred read must not advance a controller whose time base is generated audio.
        _filteredError = filtered; _clockIntegral = integral; _correction = correction;
        return true;
    }

    public void Read(out float left, out float right)
    {
        if (!Primed) { left = right = 0; return; }
        _output.Read(out left, out right);
    }
    private void ReadCapture(out float left, out float right)
    {
        if (!_queue.TryPop(out left)) Underflows++;
        right = left;
    }
    private void ReadDsp(out float left, out float right)
    {
        if (_offset == DspChain.BlockSize) {
            for (int n = 0; n < _block.Length; n++) _input.Read(out _block[n], out _);
            long start = Stopwatch.GetTimestamp();
            _chain.Process(_block, _left, _right, _block.Length, _controls);
            double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            RecentDspMs += (1-Math.Exp(-(double)_block.Length/_dspRate/.5))*(elapsed-RecentDspMs);
            WorstDspMs = Math.Max(WorstDspMs, elapsed); _totalDspMs += elapsed; _processedFrames += _block.Length;
            _offset = 0;
        }
        left = _left[_offset]; right = _right[_offset++];
    }
}
