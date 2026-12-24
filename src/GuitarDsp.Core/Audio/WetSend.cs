using NAudio.Wave;
using NAudio.CoreAudioApi;

namespace GuitarDsp.Core.Audio;

// A slow secondary device must never stall the guitar renderer.
public sealed class WetSend : IWaveProvider
{
    private readonly SpscAudioQueue _queue;
    private readonly StreamingResampler _converter;
    private readonly SampleCodec _codec;
    private readonly int _rate;
    private readonly float[] _left=new float[128], _right=new float[128];
    private int _at,_available;
    private bool _ready;
    private double _drift;
    public WaveFormat WaveFormat {get;}
    private long _dropped;
    public long Dropped=>Interlocked.Read(ref _dropped);
    public long Rebuffers {get;private set;}
    public long Delivered {get;private set;}
    public WetSend(int rate,WaveFormat format)
    {
        _rate=rate;
        _queue=new SpscAudioQueue(rate/4);
        WaveFormat=format;
        _codec=new(format);
        _converter=new(rate,format.SampleRate,Pull,adaptive:true);
    }
    public void Push(float[] l,float[] r,int count){if(!_queue.TryWrite(l,r,count))Interlocked.Add(ref _dropped,count);}
    private void Pull(out float l,out float r)
    {
        if(_available==0){_at=0;_available=_queue.Read(_left,_right,128);}
        if(_available==0){l=r=0;return;}
        l=_left[_at];r=_right[_at++];_available--;
    }
    public int Read(Span<byte> buffer)
    {
        buffer.Clear();
        int frames=buffer.Length/WaveFormat.BlockAlign;
        if(frames==0)return 0;
        int required=_converter.RequiredSourceFrames(frames);
        int target=Math.Max(_rate/40,required+_rate/100);
        int queued=_queue.Count+_available;
        if(queued>target+_rate/12){
            Interlocked.Add(ref _dropped,queued-target);
            _available=0;
            for(int skip=_queue.Count-target;skip>0;skip-=128)_queue.Read(_left,_right,Math.Min(128,skip));
            queued=_queue.Count;Rebuffers++;_ready=false;
        }
        if(queued<(_ready?required:target)){
            if(_ready)Rebuffers++;
            _ready=false;return buffer.Length;
        }
        _ready=true;
        _drift+=.02*(Math.Clamp((queued-target)/(double)_rate*.2,-.002,.002)-_drift);
        _converter.SetClockCorrection(_drift);
        for(int i=0;i<frames;i++){
            _converter.Read(out float l,out float r);
            int at=i*WaveFormat.BlockAlign;
            _codec.Write(buffer.Slice(at,_codec.Bytes),WaveFormat.Channels==1?(l+r)*.5f:l);
            if(WaveFormat.Channels>1)_codec.Write(buffer.Slice(at+_codec.Bytes,_codec.Bytes),r);
        }
        Delivered+=frames;
        return buffer.Length;
    }
}

public sealed class WetOutput : IAsyncDisposable
{
    private readonly MMDevice _device;
    private readonly WasapiPlayer _player;
    public WetSend Send {get;}
    public volatile string? Error;
    public WetOutput(string id,int rate)
    {
        using var devices=new MMDeviceEnumerator();
        _device=devices.GetDevice(id);
        try{
            using var client=_device.CreateAudioClient();
            Send=new(rate,client.MixFormat);
            _player=new WasapiPlayerBuilder().WithDevice(_device).WithSharedMode().WithLatency(20).WithMmcssThreadPriority("Audio").Build();
            try{
                _player.PlaybackStopped+=(_,e)=>Error=e.Exception?.Message ?? "Saída parada";
                _player.Init(Send);
                _player.Play();
            }catch{_player.Dispose();throw;}
        }catch{_device.Dispose();throw;}
    }
    public async ValueTask DisposeAsync(){try{await _player.DisposeAsync();}finally{_device.Dispose();}}
}
