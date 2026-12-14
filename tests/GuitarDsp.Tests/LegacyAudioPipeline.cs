// Frozen v0.10.0/c907620 pipeline for independent queue-delay regression comparison; only class renamed.
using System.Diagnostics;
using GuitarDsp.Core.Dsp;

namespace GuitarDsp.Core.Audio;

/// <summary>Capture clock -> model clock -> playback clock, including independent device drift.</summary>
internal sealed class LegacyAudioPipeline
{
    private readonly DspChain _chain;
    private readonly MonoQueue _queue;
    private readonly StreamingResampler _input, _output;
    private readonly float[] _block = new float[DspChain.BlockSize], _left = new float[DspChain.BlockSize], _right = new float[DspChain.BlockSize];
    private DspControls _controls;
    private readonly double _inputPerDsp;
    private readonly double _dspPerOutput;
    private readonly int _target;
    private readonly int _dspRate;
    private double _totalDspMs;
    private long _processedFrames;
    private int _offset = DspChain.BlockSize;
    private double _correction, _filteredError;
    public bool Primed { get; private set; }
    public long Underflows { get; private set; }
    public double WorstDspMs { get; private set; }
    public double DriftPpm => _correction * 1e6;
    public double DspLoadPercent => _processedFrames == 0 ? 0 : _totalDspMs * _dspRate / (_processedFrames * 10.0);

    public LegacyAudioPipeline(MonoQueue queue, DspChain chain, int inputRate, int dspRate, int outputRate,
        int targetInputFrames, DspControls controls)
    {
        _queue = queue; _chain = chain; _controls = controls;
        _dspRate = dspRate;
        _inputPerDsp = (double)inputRate / dspRate; _dspPerOutput = (double)dspRate / outputRate;
        _target = Math.Max(128, targetInputFrames);
        _input = new(inputRate, dspRate, ReadCapture, adaptive: true);
        _output = new(dspRate, outputRate, ReadDsp);
    }

    public void BeginRender(DspControls controls, int outputFrames = 0)
    {
        _controls = controls;
        if (!Primed) {
            // The first render buffer can be larger than a device period. Include FIR lookahead
            // and rounding to complete DSP blocks before allowing the initial pull.
            int required = (int)Math.Ceiling(Math.Ceiling((outputFrames + 33) * _dspPerOutput / DspChain.BlockSize)
                * DspChain.BlockSize * _inputPerDsp) + 64;
            Primed = _queue.Count >= Math.Max(_target, required); return;
        }
        // Inventory includes the unconsumed DSP block. Smooth packet-sized queue fluctuations.
        double error = _queue.Count + (DspChain.BlockSize - _offset) * _inputPerDsp - _target;
        _filteredError += .01 * (error - _filteredError);
        double desired = Math.Clamp(_filteredError / _target * .004, -.002, .002);
        _correction += .01 * (desired - _correction);
        _input.SetClockCorrection(_correction);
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
            WorstDspMs = Math.Max(WorstDspMs, elapsed); _totalDspMs += elapsed; _processedFrames += _block.Length;
            _offset = 0;
        }
        left = _left[_offset]; right = _right[_offset++];
    }
}
