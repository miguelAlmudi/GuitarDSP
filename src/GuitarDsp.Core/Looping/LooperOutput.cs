using NAudio.CoreAudioApi;
using NAudio.Wave;
using GuitarDsp.Core.Audio;

namespace GuitarDsp.Core.Looping;

/// <summary>Separate shared renderer: preset reloads never close the looper's output.</summary>
public sealed class LooperOutput : IAsyncDisposable
{
    private readonly MMDevice _device;
    private readonly WasapiPlayer _player;
    private readonly Source _source;
    public string DeviceId {get;}
    public int SampleRate=>_source.WaveFormat.SampleRate;
    public static int ReadSampleRate(string deviceId)
    {
        using var enumerator=new MMDeviceEnumerator();using var device=enumerator.GetDevice(deviceId);
        using var client=device.CreateAudioClient();return client.MixFormat.SampleRate;
    }
    public string? Error {get;private set;}
    public bool LowLatencyActive=>_player.LowLatencyActive;
    public long RenderedFrames=>Interlocked.Read(ref _source.Rendered);
    public LooperOutput(FourTrackLooper looper,string deviceId,bool testMuted=false)
    {
        DeviceId=deviceId;using var enumerator=new MMDeviceEnumerator();_device=enumerator.GetDevice(deviceId);
        try{using var client=_device.CreateAudioClient();var format=client.MixFormat;
            if(format.SampleRate!=looper.SampleRate)throw new InvalidOperationException($"As pistas estão em {looper.SampleRate} Hz; escolha uma saída nessa taxa para usar esta sessão.");
            _source=new(looper,format,testMuted);_player=new WasapiPlayerBuilder().WithDevice(_device).WithSharedMode().WithLatency(20).WithLowLatency().WithMmcssThreadPriority("Audio").Build();
            try{_player.PlaybackStopped+=(_,e)=>{if(e.Exception!=null)Error=e.Exception.Message;};_player.Init(_source);_player.Play();}catch{_player.Dispose();throw;}
        }catch{_device.Dispose();throw;}
    }
    public async ValueTask DisposeAsync(){await _player.DisposeAsync();_device.Dispose();}
    private sealed class Source : IWaveProvider
    {
        private readonly FourTrackLooper _looper;private readonly SampleCodec _encoder;private readonly bool _muted;
        private readonly float[] _left=new float[128],_right=new float[128];public long Rendered;
        public WaveFormat WaveFormat {get;}
        public Source(FourTrackLooper looper,WaveFormat format,bool muted){_looper=looper;WaveFormat=format;_encoder=new(format);_muted=muted;}
        public int Read(Span<byte> buffer)
        {
            int frames=buffer.Length/WaveFormat.BlockAlign;buffer.Clear();
            for(int offset=0;offset<frames;offset+=128){int count=Math.Min(128,frames-offset);_looper.Render(_left,_right,count);
                if(!_muted)for(int n=0;n<count;n++){int at=(offset+n)*WaveFormat.BlockAlign;float l=_left[n],r=_right[n];_encoder.Write(buffer.Slice(at,_encoder.Bytes),WaveFormat.Channels==1?(l+r)*.5f:l);if(WaveFormat.Channels>1)_encoder.Write(buffer.Slice(at+_encoder.Bytes,_encoder.Bytes),r);}
            }
            Interlocked.Add(ref Rendered,frames);return frames*WaveFormat.BlockAlign;
        }
    }
}
