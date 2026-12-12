using System.Diagnostics;

namespace GuitarDsp.Core.Tuning;

public sealed record TunerReading(PitchEstimate Pitch, long Timestamp, int Generation);

// One capture producer and one analysis consumer. Capture never takes a lock,
// performs pitch detection, allocates a frame, or waits for the analysis worker.
public sealed class LiveTuner : IDisposable
{
    private const int Capacity = 8192;
    private readonly float[] _ring = new float[Capacity];
    private readonly AutoResetEvent _ready = new(false);
    private readonly ManualResetEvent _stop = new(false);
    private readonly Thread _worker;
    private readonly PitchDetector _detector;
    private readonly int _decimation;
    private readonly double _dcCoefficient, _lowCoefficient;
    private int _decimationCounter, _enabled, _generation, _disposed;
    private long _written, _published, _validAfter;
    private double _previousInput, _dc, _low1, _low2;
    private TunerReading? _reading;
    private string? _error;
    public TunerReading? Reading
    {
        get {
            var reading = Volatile.Read(ref _reading);
            return IsEnabled && reading?.Generation == Volatile.Read(ref _generation) ? reading : null;
        }
    }
    public string? Error => Volatile.Read(ref _error);
    public bool IsEnabled => Volatile.Read(ref _enabled) != 0;

    public LiveTuner(int sampleRate)
    {
        if (sampleRate is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        _decimation = Math.Max(1, (int)Math.Ceiling(sampleRate / 12000.0));
        _detector = new((double)sampleRate / _decimation);
        _dcCoefficient = Math.Exp(-2 * Math.PI * 20 / sampleRate);
        _lowCoefficient = 1 - Math.Exp(-2 * Math.PI * 1500 / sampleRate);
        _worker = new Thread(Analyze) { IsBackground = true, Name = "GuitarDSP Tuner", Priority = ThreadPriority.BelowNormal };
        _worker.Start();
    }
    public void SetEnabled(bool enabled)
    {
        if (Volatile.Read(ref _disposed) != 0 || enabled == IsEnabled) return;
        Volatile.Write(ref _enabled, 0);
        Interlocked.Increment(ref _generation);
        Volatile.Write(ref _reading, null);
        Volatile.Write(ref _validAfter, Volatile.Read(ref _published) + PitchDetector.FrameSize);
        Volatile.Write(ref _enabled, enabled ? 1 : 0);
    }
    public void Push(float sample)
    {
        if (!IsEnabled) return;
        if (!float.IsFinite(sample)) sample = 0;
        _dc = sample - _previousInput + _dcCoefficient * _dc; _previousInput = sample;
        _low1 += _lowCoefficient * (_dc - _low1); _low2 += _lowCoefficient * (_low1 - _low2);
        if (Math.Abs(_dc) < 1e-20) _dc = 0;
        if (Math.Abs(_low1) < 1e-20) _low1 = 0;
        if (Math.Abs(_low2) < 1e-20) _low2 = 0;
        if (++_decimationCounter < _decimation) return;
        _decimationCounter = 0;
        _ring[(int)(_written & (Capacity - 1))] = (float)_low2; _written++;
        Volatile.Write(ref _published, _written);
        if ((_written & 511) == 0) _ready.Set();
    }
    private bool Snapshot(float[] frame)
    {
        long end = Volatile.Read(ref _published);
        if (end < Volatile.Read(ref _validAfter) || end < frame.Length) return false;
        long begin = end - frame.Length;
        for (int n = 0; n < frame.Length; n++) frame[n] = _ring[(int)((begin + n) & (Capacity - 1))];
        return Volatile.Read(ref _published) - end <= Capacity - frame.Length;
    }
    private void Analyze()
    {
        var frame = new float[PitchDetector.FrameSize]; var waits = new WaitHandle[] { _stop, _ready };
        try {
            while (WaitHandle.WaitAny(waits) != 0) {
                int generation = Volatile.Read(ref _generation);
                if (!IsEnabled || !Snapshot(frame)) continue;
                var estimate = _detector.Analyze(frame);
                if (IsEnabled && generation == Volatile.Read(ref _generation))
                    Volatile.Write(ref _reading, new TunerReading(estimate, Stopwatch.GetTimestamp(), generation));
            }
        } catch (Exception ex) { Volatile.Write(ref _error, ex.Message); Volatile.Write(ref _reading, null); }
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Volatile.Write(ref _enabled, 0); _stop.Set(); _worker.Join(); _ready.Dispose(); _stop.Dispose();
    }
}
