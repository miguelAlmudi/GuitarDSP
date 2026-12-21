using System.Collections.Concurrent;
using GuitarDsp.Core.Audio;

namespace GuitarDsp.Core.Looping;

public sealed record LoopTrackState(int Index,int Frames,int RecordedFrames,bool Playing,bool Muted,bool Loop,float VolumeDb,long Revision);
public sealed record LoopState(int SampleRate,int CycleFrames,long Position,int RecordingTrack,bool Waiting,long InputMissing,long InputDropped,long Clipped,float Peak,bool SourceAvailable,LoopTrackState[] Tracks);
public sealed record LoopClip(float[] Samples,int Frames,bool Loop=true,bool Muted=false,float VolumeDb=-6);
public sealed record LoopSnapshot(int SampleRate,LoopClip[] Tracks,float MasterDb=-6,int CycleFrames=0);

/// <summary>One renderer owns all track state and buffers. One wet producer supplies a bounded
/// stereo queue. UI commands never do disk I/O or allocate on the render thread.</summary>
public sealed class FourTrackLooper
{
    public const int TrackCount=4,MaximumSeconds=60;
    private sealed class Track(int capacity){public readonly float[] Samples=new float[capacity*2];public int Length,Valid,Cursor,Playing,Muted,Loop=1;public float Db=-6,Gain=.5011872f,Smoothed;public long Revision;}
    private enum Op{Record,EndRecord,Play,Pause,PlayAll,StopAll,Clear,ClearAll}
    private readonly record struct Command(Op Op,int Track=0,bool Sync=true);
    private readonly Track[] _tracks;
    private readonly ConcurrentQueue<Command> _commands=new();
    private readonly SpscAudioQueue _input=new(16384);
    private readonly float[] _wetL=new float[128],_wetR=new float[128];
    private int _source,_intent,_record=-1,_written,_waiting,_inputPrimed,_sync,_cycle,_active,_available,_inputOffset;
    private long _position,_missing,_dropped,_clipped;
    private float _peak,_masterDb=-6,_master=.5011872f;
    public int SampleRate {get;}
    public int CapacityFrames {get;}
    public bool RecordingRequested=>Volatile.Read(ref _intent)!=0;
    public bool SourceAvailable=>Volatile.Read(ref _source)!=0;
    public float MasterDb {get=>Volatile.Read(ref _masterDb);set{ValidateDb(value);Volatile.Write(ref _masterDb,value);}}
    public FourTrackLooper(int sampleRate,int maximumSeconds=MaximumSeconds)
    {
        if(sampleRate is <8000 or >96000 || maximumSeconds is <1 or >MaximumSeconds)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        SampleRate=sampleRate;CapacityFrames=checked(sampleRate*maximumSeconds);
        _tracks=Enumerable.Range(0,TrackCount).Select(_=>new Track(CapacityFrames)).ToArray();
    }
    private static void ValidateDb(float value){if(!float.IsFinite(value) || value is < -60 or >6)throw new ArgumentOutOfRangeException(nameof(value));}
    private Track Get(int index)=>index is >=0 and <TrackCount?_tracks[index]:throw new ArgumentOutOfRangeException(nameof(index));
    public void SetSourceAvailable(bool available)=>Volatile.Write(ref _source,available?1:0);
    public bool BeginRecording(int index,bool sync=true)
    {
        var t=Get(index);if(!SourceAvailable || Volatile.Read(ref t.Length)>0 || Interlocked.CompareExchange(ref _intent,1,0)!=0)return false;
        _commands.Enqueue(new(Op.Record,index,sync));return true;
    }
    public void EndRecording()=>_commands.Enqueue(new(Op.EndRecord));
    public void Play(int index){Get(index);_commands.Enqueue(new(Op.Play,index));}
    public void Pause(int index){Get(index);_commands.Enqueue(new(Op.Pause,index));}
    public void PlayAll()=>_commands.Enqueue(new(Op.PlayAll));
    public void StopAll()=>_commands.Enqueue(new(Op.StopAll));
    public void Clear(int index){Get(index);_commands.Enqueue(new(Op.Clear,index));}
    public void ClearAll()=>_commands.Enqueue(new(Op.ClearAll));
    public void SetVolume(int index,float db){ValidateDb(db);Volatile.Write(ref Get(index).Db,db);}
    public void SetMuted(int index,bool muted)=>Volatile.Write(ref Get(index).Muted,muted?1:0);
    public void SetLoop(int index,bool loop)=>Volatile.Write(ref Get(index).Loop,loop?1:0);
    public void PushWet(float[] left,float[] right,int count,int sampleRate)
    {
        if(!RecordingRequested || sampleRate!=SampleRate)return;
        if(!_input.TryWrite(left,right,count))Interlocked.Add(ref _dropped,count);
    }
    private void DrainInput(){for(int n=0;n<_input.Capacity/128 && _input.Read(_wetL,_wetR,128)>0;n++){} _available=_inputOffset=0;}
    private void FinishRecording(bool afterSample=false)
    {
        if(_record>=0 && _written>0){var t=_tracks[_record];t.Valid=_written;
            int length=_sync!=0 && _cycle>0?_cycle:_written;
            t.Cursor=_cycle>0 && _sync!=0?(int)((_position+(afterSample?1:0))%length):0;
            Volatile.Write(ref t.Length,length);t.Playing=1;Interlocked.Increment(ref t.Revision);
            if(_cycle==0){_cycle=length;_position=0;}_active=1;
        }
        _record=-1;_written=0;_waiting=0;Volatile.Write(ref _intent,0);
    }
    private void ClearTrack(int i){var t=_tracks[i];t.Playing=0;Volatile.Write(ref t.Length,0);t.Valid=t.Cursor=0;Interlocked.Increment(ref t.Revision);}
    private void Commands()
    {
        for(int n=0;n<32 && _commands.TryDequeue(out var command);n++)switch(command.Op){
            case Op.Record:
                if(_record>=0 || _tracks[command.Track].Length>0 || !SourceAvailable){Volatile.Write(ref _intent,0);break;}
                DrainInput();_record=command.Track;_written=0;_waiting=1;_inputPrimed=0;_sync=command.Sync?1:0;
                if(_cycle>0 && command.Sync){foreach(var t in _tracks)if(t.Length>0)t.Playing=1;_active=1;}
                break;
            case Op.EndRecord:FinishRecording();break;
            case Op.Play: {var t=_tracks[command.Track];if(t.Length>0){t.Cursor=_active!=0?(int)(_position%t.Length):0;t.Playing=1;_active=1;}}break;
            case Op.Pause:_tracks[command.Track].Playing=0;break;
            case Op.PlayAll:if(_record>=0)break;foreach(var t in _tracks){t.Cursor=0;t.Playing=t.Length>0?1:0;}_position=0;_active=1;break;
            case Op.StopAll:FinishRecording();foreach(var t in _tracks){t.Playing=0;t.Cursor=0;}_active=0;_position=0;break;
            case Op.Clear:if(_record==command.Track)FinishRecording();ClearTrack(command.Track);break;
            case Op.ClearAll:FinishRecording();for(int i=0;i<TrackCount;i++)ClearTrack(i);_cycle=0;_position=0;_active=0;break;
        }
        bool any=false;foreach(var t in _tracks)any|=t.Length>0;
        if(!any && _record<0){_cycle=0;_active=0;_position=0;}
    }
    public void Render(float[] left,float[] right,int count)
    {
        if(count<0 || count>left.Length || count>right.Length)throw new ArgumentOutOfRangeException(nameof(count));
        Commands();if(_record>=0 && !SourceAvailable)FinishRecording();
        float masterTarget=MathF.Pow(10,MasterDb/20),smooth=1-MathF.Exp(-1f/(.005f*SampleRate));
        foreach(var t in _tracks)t.Gain=t.Muted!=0?0:MathF.Pow(10,Volatile.Read(ref t.Db)/20);
        float peak=0;
        for(int n=0;n<count;n++){
            if(_record>=0 && _inputPrimed==0 && _input.Count>=Math.Min(512,CapacityFrames))_inputPrimed=1;
            if(_record>=0 && _waiting!=0 && _inputPrimed!=0 && (_cycle==0 || _sync==0 || _position%_cycle==0)){_waiting=0;}
            float inL=0,inR=0;
            if(_record>=0 && _inputPrimed!=0){
                if(_available==0){_available=_input.Read(_wetL,_wetR,128);_inputOffset=0;}
                if(_available>0){inL=_wetL[_inputOffset];inR=_wetR[_inputOffset++];_available--;}
                else if(_waiting==0)Interlocked.Increment(ref _missing);
            }
            float l=0,r=0;bool playing=false;
            foreach(var t in _tracks){t.Smoothed+=smooth*(t.Gain-t.Smoothed);if(Math.Abs(t.Smoothed)<1e-20f)t.Smoothed=0;if(t.Playing==0 || t.Length==0)continue;playing=true;
                int frame=t.Cursor;float envelope=1;int fade=Math.Min(128,t.Length/8);
                if(fade>0)envelope=Math.Min(1,Math.Min((float)frame/fade,(float)(t.Length-1-frame)/fade));
                if(frame<t.Valid){l+=t.Samples[2*frame]*t.Smoothed*envelope;r+=t.Samples[2*frame+1]*t.Smoothed*envelope;}
                if(++t.Cursor>=t.Length){t.Cursor=0;if(Volatile.Read(ref t.Loop)==0)t.Playing=0;}
            }
            _master+=smooth*(masterTarget-_master);l*=_master;r*=_master;
            if(!float.IsFinite(l) || !float.IsFinite(r)){l=r=0;_clipped++;}
            if(Math.Abs(l)>.95f || Math.Abs(r)>.95f)_clipped++;
            left[n]=Math.Clamp(l,-.95f,.95f);right[n]=Math.Clamp(r,-.95f,.95f);peak=Math.Max(peak,Math.Max(Math.Abs(left[n]),Math.Abs(right[n])));
            bool firstCompletion=false;
            if(_record>=0 && _waiting==0){var t=_tracks[_record];t.Samples[_written*2]=float.IsFinite(inL)?inL:0;t.Samples[_written*2+1]=float.IsFinite(inR)?inR:0;_written++;
                int limit=_sync!=0 && _cycle>0?_cycle:CapacityFrames;
                if(_written>=limit){firstCompletion=_cycle==0;FinishRecording(afterSample:true);}
            }
            if(!firstCompletion && (_active!=0 || playing || _record>=0 && _cycle>0))_position++;
        }
        Volatile.Write(ref _peak,peak);
    }
    public LoopState State()=>new(SampleRate,Volatile.Read(ref _cycle),Interlocked.Read(ref _position),RecordingRequested?Volatile.Read(ref _record):-1,Volatile.Read(ref _waiting)!=0,
        Interlocked.Read(ref _missing),Interlocked.Read(ref _dropped),Interlocked.Read(ref _clipped),Volatile.Read(ref _peak),SourceAvailable,
        _tracks.Select((t,i)=>new LoopTrackState(i,Volatile.Read(ref t.Length),i==_record?Volatile.Read(ref _written):Volatile.Read(ref t.Valid),t.Playing!=0,t.Muted!=0,t.Loop!=0,Volatile.Read(ref t.Db),Interlocked.Read(ref t.Revision))).ToArray());
    // Caller prevents new recording/clear commands while copying; playback may continue.
    public LoopSnapshot Snapshot()
    {
        if(RecordingRequested)throw new InvalidOperationException("Finalize a gravação antes de salvar.");
        return new(SampleRate,_tracks.Select(t=>{int length=Volatile.Read(ref t.Length);var data=new float[length*2];Array.Copy(t.Samples,data,Math.Min(length,t.Valid)*2);return new LoopClip(data,length,t.Loop!=0,t.Muted!=0,t.Db);}).ToArray(),MasterDb,Volatile.Read(ref _cycle));
    }
    // Load before attaching this session to a renderer.
    public static FourTrackLooper FromSnapshot(LoopSnapshot snapshot,int maximumSeconds=MaximumSeconds)
    {
        if(snapshot.Tracks.Length!=TrackCount)throw new InvalidDataException("Sessão deve ter quatro pistas.");
        var session=new FourTrackLooper(snapshot.SampleRate,maximumSeconds);session.MasterDb=snapshot.MasterDb;
        for(int i=0;i<TrackCount;i++){var clip=snapshot.Tracks[i];if(clip.Frames<0 || clip.Frames>session.CapacityFrames || clip.Samples.Length!=clip.Frames*2 || clip.Samples.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Pista inválida.");
            var t=session._tracks[i];Array.Copy(clip.Samples,t.Samples,clip.Samples.Length);t.Length=t.Valid=clip.Frames;t.Db=clip.VolumeDb;ValidateDb(t.Db);t.Loop=clip.Loop?1:0;t.Muted=clip.Muted?1:0;t.Revision=1;if(session._cycle==0 && t.Length>0)session._cycle=t.Length;
        }if(snapshot.CycleFrames<0 || snapshot.CycleFrames>session.CapacityFrames)throw new InvalidDataException("Ciclo inválido.");if(snapshot.CycleFrames>0)session._cycle=snapshot.CycleFrames;return session;
    }

    // Call only after detaching capture, stopping the renderer and applying queued commands.
    // Offline conversion keeps pitch/duration; no resampler is added to live playback/capture.
    public FourTrackLooper ChangeSampleRate(int sampleRate)
    {
        if(sampleRate is <8000 or >96000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        if(RecordingRequested || SourceAvailable)throw new InvalidOperationException("Pare a captura antes de converter a sessão.");
        if(sampleRate==SampleRate)return this;
        var result=new FourTrackLooper(sampleRate,CapacityFrames/SampleRate);
        double ratio=(double)sampleRate/SampleRate;
        int Frames(int value)=>value==0?0:Math.Clamp((int)Math.Round(value*ratio,MidpointRounding.AwayFromZero),1,result.CapacityFrames);
        result._cycle=Frames(_cycle);result._position=(long)Math.Round(_position*ratio);result._active=_active;
        result._masterDb=_masterDb;result._master=_master;
        for(int i=0;i<TrackCount;i++){
            var source=_tracks[i];var target=result._tracks[i];
            target.Length=target.Valid=Frames(source.Length);target.Cursor=target.Length==0?0:Math.Min(target.Length-1,(int)Math.Round(source.Cursor*ratio));
            target.Playing=source.Playing;target.Muted=source.Muted;target.Loop=source.Loop;target.Db=source.Db;target.Gain=source.Gain;target.Smoothed=source.Smoothed;target.Revision=source.Revision;
            if(target.Length==0)continue;
            int at=0;
            var converter=new StreamingResampler(SampleRate,sampleRate,(out float l,out float r)=>{
                l=at<source.Valid?source.Samples[at*2]:0;r=at<source.Valid?source.Samples[at*2+1]:0;at++;
            });
            for(int n=0;n<target.Length;n++){
                converter.Read(out float l,out float r);
                if(!float.IsFinite(l) || !float.IsFinite(r))throw new InvalidDataException("Áudio inválido na conversão da sessão.");
                target.Samples[n*2]=l;target.Samples[n*2+1]=r;
            }
        }
        return result;
    }
}
