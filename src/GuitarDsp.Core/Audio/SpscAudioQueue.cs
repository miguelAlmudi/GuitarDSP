namespace GuitarDsp.Core.Audio;

// One producer and one consumer own separate monotonically increasing cursors.
// Publish only after copying complete frames; never overwrite a consumer's samples.
public sealed class SpscAudioQueue : IMonoSource
{
    private readonly float[] _left,_right;
    private readonly int _mask;
    private long _read,_write,_dropped;
    public int Capacity=>_left.Length;
    public long ReadPosition=>Volatile.Read(ref _read);
    public long WritePosition=>Volatile.Read(ref _write);
    public int Count {
        get {long read=Volatile.Read(ref _read),write=Volatile.Read(ref _write);return (int)Math.Clamp(write-read,0,Capacity);}
    }
    public long Dropped=>Interlocked.Read(ref _dropped);
    public SpscAudioQueue(int capacity)
    {
        if(capacity<2 || capacity>1<<24)throw new ArgumentOutOfRangeException(nameof(capacity));
        int size=2;while(size<capacity)size<<=1;
        _left=new float[size];_right=new float[size];_mask=size-1;
    }
    public bool TryPush(float value)
    {
        long write=_write;
        if(write-Volatile.Read(ref _read)>=Capacity){_dropped++;return false;}
        _left[(int)write&_mask]=value;
        Volatile.Write(ref _write,write+1);return true;
    }
    public bool TryPop(out float value)
    {
        long read=_read;
        if(read>=Volatile.Read(ref _write)){value=0;return false;}
        value=_left[(int)read&_mask];Volatile.Write(ref _read,read+1);return true;
    }
    public bool TryWrite(float[] left,float[] right,int count)
    {
        if(count<0 || count>left.Length || count>right.Length)throw new ArgumentOutOfRangeException(nameof(count));
        long write=_write;if(Capacity-(write-Volatile.Read(ref _read))<count)return false;
        for(int n=0;n<count;n++){int at=(int)(write+n)&_mask;_left[at]=left[n];_right[at]=right[n];}
        Volatile.Write(ref _write,write+count);return true;
    }
    public int Read(float[] left,float[] right,int maxCount)
    {
        if(maxCount<0 || maxCount>left.Length || maxCount>right.Length)throw new ArgumentOutOfRangeException(nameof(maxCount));
        long read=_read;int count=(int)Math.Min(maxCount,Volatile.Read(ref _write)-read);
        for(int n=0;n<count;n++){int at=(int)(read+n)&_mask;left[n]=_left[at];right[n]=_right[at];}
        Volatile.Write(ref _read,read+count);return count;
    }
}
