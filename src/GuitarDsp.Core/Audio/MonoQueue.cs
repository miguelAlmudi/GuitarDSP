namespace GuitarDsp.Core.Audio;

// Single-owner queue for legacy/offline pipelines. Live I/O uses SpscAudioQueue.
public interface IMonoSource { int Count { get; } bool TryPop(out float value); }
public sealed class MonoQueue(int capacity) : IMonoSource
{
    private readonly float[] _data = new float[capacity > 1 ? capacity : throw new ArgumentOutOfRangeException(nameof(capacity))];
    private int _read, _write;
    public int Count { get; private set; }
    public long Dropped { get; private set; }
    public void Push(float value)
    {
        if (Count == _data.Length) { _read = (_read + 1) % _data.Length; Count--; Dropped++; }
        _data[_write] = value; _write = (_write + 1) % _data.Length; Count++;
    }
    public bool TryPop(out float value)
    {
        if (Count == 0) { value = 0; return false; }
        value = _data[_read]; _read = (_read + 1) % _data.Length; Count--; return true;
    }
}
