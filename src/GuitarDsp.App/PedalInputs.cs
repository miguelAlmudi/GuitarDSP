using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace GuitarDsp.App;

// WinMM joystick IDs and MIDI ports are local Windows slot numbers.
// Poll only subscribed devices, with periodic rediscovery for USB reconnects.
internal sealed class PedalInputs : IDisposable
{
    [DllImport("winmm.dll")] static extern uint joyGetNumDevs();
    [DllImport("winmm.dll")] static extern uint joyGetPosEx(uint id,[In,Out] uint[] info);
    [DllImport("winmm.dll")] static extern uint midiInGetNumDevs();
    [DllImport("winmm.dll")] static extern uint midiInOpen(out nint handle,uint id,nint window,nint instance,uint flags);
    [DllImport("winmm.dll")] static extern uint midiInStart(nint handle);
    [DllImport("winmm.dll")] static extern uint midiInStop(nint handle);
    [DllImport("winmm.dll")] static extern uint midiInClose(nint handle);

    private readonly DispatcherTimer _timer=new(){Interval=TimeSpan.FromMilliseconds(10)};
    private readonly Dictionary<uint,Pad> _pads=[];
    private readonly Dictionary<nint,uint> _midi=[];
    private readonly Dictionary<string,float> _last=[];
    private HwndSource? _source;
    private Action<string,float>? _signal;
    private string[] _ids=[];
    private bool _learn;
    private long _nextScan;
    private sealed class Pad
    {
        public readonly uint[] Data=new uint[13];
        public readonly float[] Rest=new float[6];
        public readonly float[] Last=new float[6];
        public uint Buttons,Hat;
        public bool Ready;
    }
    public void Init(HwndSource source,Action<string,float> signal)
    {
        _source=source;_signal=signal;source.AddHook(Message);
        _timer.Tick+=(_,_)=>Poll();
    }
    public void Watch(string[] ids,bool learn)
    {
        _ids=ids;_learn=learn;
        if(_source==null)return;
        _nextScan=0;
        if(learn || ids.Any(k=>k.StartsWith('J') && k.Length>1 || k.StartsWith('M') && k.Length>1))_timer.Start();
        else _timer.Stop();
        Scan();
    }
    private bool Wanted(string prefix)=>_learn || _ids.Any(k=>k.StartsWith(prefix,StringComparison.Ordinal));
    private void Scan()
    {
        _nextScan=Environment.TickCount64+1200;
        foreach(var pair in _midi.ToArray())
            if(!Wanted($"M{pair.Value}-") || pair.Value>=midiInGetNumDevs())CloseMidi(pair.Key);
        foreach(uint id in _pads.Keys.ToArray())if(!Wanted($"J{id}-"))_pads.Remove(id);
        if(!_timer.IsEnabled)return;
        for(uint i=0;i<Math.Min(16u,joyGetNumDevs());i++)
            if(Wanted($"J{i}-") && !_pads.ContainsKey(i)){
                var pad=new Pad();
                if(Read(i,pad))_pads[i]=pad;
            }
        for(uint i=0;i<Math.Min(100u,midiInGetNumDevs());i++)
            if(Wanted($"M{i}-") && !_midi.ContainsValue(i) && midiInOpen(out var h,i,_source!.Handle,0,0x10000)==0){
                if(midiInStart(h)==0)_midi[h]=i;else midiInClose(h);
            }
    }
    private void CloseMidi(nint h)
    {
        if(!_midi.Remove(h,out uint id))return;
        midiInStop(h);midiInClose(h);Release($"M{id}-");
    }
    private nint Message(nint window,int msg,nint handle,nint data,ref bool handled)
    {
        if(_midi.TryGetValue(handle,out uint port)){
            if(msg==0x3C2)CloseMidi(handle);
            if(msg==0x3C3 && DecodeMidi(port,(int)data,out var key,out float value))Emit(key,value);
        }
        return 0;
    }
    internal static bool DecodeMidi(uint port,int data,out string key,out float value)
    {
        int command=data&240,number=(data>>8)&127,v=(data>>16)&127;
        key=$"M{port}-{data&15}-{(command==176?"CC":"N")}{number}";
        value=command==176?v/127f:command==144 && v>0?1:0;
        return command is 128 or 144 or 176;
    }
    private void Emit(string key,float value)
    {
        if(_last.GetValueOrDefault(key)==value)return;
        _last[key]=value;_signal?.Invoke(key,value);
    }
    private void Release(string prefix)
    {
        foreach(var key in _last.Keys.Where(k=>k.StartsWith(prefix,StringComparison.Ordinal)).ToArray()){
            _last.Remove(key);_signal?.Invoke(key,-1);
        }
    }
    private static bool Read(uint id,Pad p)
    {
        p.Data[0]=52;p.Data[1]=255;
        return joyGetPosEx(id,p.Data)==0;
    }
    internal static float Axis(float raw,float rest)
    {
        float delta=raw-rest;
        float span=delta>=0?1-rest:rest;
        return span<.1f?0:Math.Sign(delta)*Math.Clamp((Math.Abs(delta)/span-.09f)/.91f,0,1);
    }
    private void Poll()
    {
        if(Environment.TickCount64>=_nextScan)Scan();
        foreach(var pair in _pads.ToArray()){
            uint id=pair.Key;var p=pair.Value;
            if(!Read(id,p)){_pads.Remove(id);Release($"J{id}-");continue;}
            uint buttons=p.Data[8],hat=p.Data[10];
            if(!p.Ready){
                p.Ready=true;p.Buttons=buttons;p.Hat=hat;
                for(int j=0;j<6;j++)p.Rest[j]=p.Data[j+2]/65535f;
                continue;
            }
            uint changed=p.Buttons^buttons;p.Buttons=buttons;
            for(int i=0;changed!=0;i++,changed>>=1)
                if((changed&1)!=0)Emit($"J{id}-B{i+1}",(buttons&(1u<<i))==0?0:1);
            if(hat!=p.Hat){
                if(p.Hat<36000)Emit($"J{id}-P{p.Hat/4500}",0);
                if(hat<36000)Emit($"J{id}-P{hat/4500}",1);
                p.Hat=hat;
            }
            for(int j=0;j<6;j++){
                float v=Axis(p.Data[j+2]/65535f,p.Rest[j]);
                if(v==p.Last[j] || v!=0 && Math.Abs(v-p.Last[j])<.01f)continue;
                float old=p.Last[j];p.Last[j]=v;
                if(old*v<=0 && old!=0)Emit($"J{id}-A{j}{(old>0?"+":"-")}",0);
                if(v!=0)Emit($"J{id}-A{j}{(v>0?"+":"-")}",Math.Abs(v));
            }
        }
    }
    public void Dispose()
    {
        _timer.Stop();_signal=null;_source?.RemoveHook(Message);
        foreach(var h in _midi.Keys.ToArray())CloseMidi(h);
    }
}
