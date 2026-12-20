using GuitarDsp.Core.Looping;
using NAudio.Wave;

static class LooperChecks
{
    public static void Profile(string root)
    {
        var clips=Enumerable.Range(0,4).Select(_=>new LoopClip(Enumerable.Range(0,48000*2).Select(n=>(float)(.05*Math.Sin(n*.03))).ToArray(),48000)).ToArray();
        var session=FourTrackLooper.FromSnapshot(new(48000,clips),1);session.PlayAll();var x=new float[128];var y=new float[128];
        for(int n=0;n<200;n++)session.Render(x,y,128);var times=new double[6000];long allocated=GC.GetAllocatedBytesForCurrentThread();
        for(int n=0;n<times.Length;n++){long start=System.Diagnostics.Stopwatch.GetTimestamp();session.Render(x,y,128);times[n]=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;}
        allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;Array.Sort(times);
        string result=FormattableString.Invariant($"Four stereo tracks, 48000 Hz/128 frames; mean {times.Average():F6} ms; p95 {times[(int)(times.Length*.95)]:F6} ms; max {times[^1]:F6} ms; managed bytes {allocated}. Offline mixer only; not physical latency or total CPU.");
        Console.WriteLine(result);File.WriteAllText(Path.Combine(root,"validation","v0.18-looper-profile.txt"),result);
    }
    private static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    private static void Apply(FourTrackLooper s)=>s.Render([],[],0);
    private static void Record(FourTrackLooper s,int track,int frames,float left,float right,bool sync=false)
    {
        s.SetSourceAvailable(true);Check(s.BeginRecording(track,sync),"Could not arm");Apply(s);
        var x=Enumerable.Repeat(left,512).ToArray();var y=Enumerable.Repeat(right,512).ToArray();var l=new float[512];var r=new float[512];
        for(int at=0;at<frames;at+=512){int n=Math.Min(512,frames-at);s.PushWet(x,y,n,s.SampleRate);s.Render(l,r,n);}
        s.EndRecording();Apply(s);
    }
    public static void Run(Action<string,Action> test,string scratch)
    {
        test("Looper wet capture preserves stereo and does not record existing loop playback",()=>{
            var s=new FourTrackLooper(8000,2);Record(s,0,1024,.2f,-.3f);Record(s,1,1024,.1f,.15f,true);
            var snap=s.Snapshot();Check(snap.Tracks[0].Frames==1024 && snap.Tracks[1].Frames==1024,"Lengths");
            Check(snap.Tracks[0].Samples.Where((_,i)=>i%2==0).All(v=>v==.2f) && snap.Tracks[0].Samples.Where((_,i)=>i%2==1).All(v=>v==-.3f),"Stereo wet changed");
            Check(snap.Tracks[1].Samples.Where((_,i)=>i%2==0).All(v=>v==.1f),"Loop fed back into recording");
        });
        test("Looper four channels mix with independent volume mute loop and one-shot playback",()=>{
            var clips=Enumerable.Range(0,4).Select(_=>new LoopClip(Enumerable.Repeat(.1f,2048).ToArray(),1024,VolumeDb:0)).ToArray();
            var s=FourTrackLooper.FromSnapshot(new(8000,clips,0));var l=new float[128];var r=new float[128];s.PlayAll();
            for(int n=0;n<4;n++)s.Render(l,r,128);Check(Math.Abs(l[64]-.4)<.001,"Four track sum");
            s.SetMuted(0,true);for(int n=0;n<4;n++)s.Render(l,r,128);Check(l.Max()<.301,"Mute failed");
            s.SetVolume(1,-6);for(int n=0;n<4;n++)s.Render(l,r,128);Check(l.Max()<.252,"Volume failed");
            s.StopAll();Apply(s);s.SetLoop(2,false);s.Play(2);for(int n=0;n<9;n++)s.Render(l,r,128);Check(s.State().Tracks[2].Playing==false && l.All(v=>v==0),"One-shot did not end");
        });
        test("Looper synchronized recording waits for cycle and pads an early stop with silence",()=>{
            var s=new FourTrackLooper(8000,2);Record(s,0,2048,.2f,.2f);var l=new float[512];var r=new float[512];s.Render(l,r,512);
            s.BeginRecording(1,true);Apply(s);var x=Enumerable.Repeat(.3f,4096).ToArray();s.PushWet(x,x,4096,8000);
            s.Render(l,r,512);Check(s.State().Waiting && s.State().Tracks[1].RecordedFrames==0,"Did not wait for boundary");
            for(int n=0;n<3;n++)s.Render(l,r,512);s.EndRecording();Apply(s);
            var clip=s.Snapshot().Tracks[1];Check(clip.Frames==2048,"Early stop lost cycle length");
            Check(clip.Samples.Take(1024).All(v=>v==.3f) && clip.Samples.Skip(1024).All(v=>v==0),"Early stop did not pad silence");
        });
        test("Looper recording limit and source interruption finalize safely without losing other tracks",()=>{
            var s=new FourTrackLooper(8000,1);Record(s,0,8192,.1f,.1f);Check(s.State().Tracks[0].Frames==8000 && !s.RecordingRequested,"Capacity not enforced");
            s.BeginRecording(1,false);Apply(s);var x=Enumerable.Repeat(.2f,512).ToArray();s.PushWet(x,x,512,8000);s.Render(x,new float[512],512);s.SetSourceAvailable(false);Apply(s);
            Check(!s.RecordingRequested && s.State().Tracks[1].Frames==512 && s.State().Tracks[0].Frames==8000,"Source interruption lost tracks");
            Check(!s.BeginRecording(2),"Recorded without monitor");s.SetSourceAvailable(true);Check(!s.BeginRecording(0),"Overwrote occupied track");
        });
        test("Looper clear reuse does not reveal old audio and rate mismatch is not captured",()=>{
            var s=new FourTrackLooper(8000,2);Record(s,0,1024,.25f,.25f);s.Clear(0);Apply(s);Record(s,0,512,.1f,.1f);
            Check(s.Snapshot().Tracks[0].Samples.Length==1024 && s.Snapshot().Tracks[0].Samples.All(v=>v==.1f),"Old data leaked");
            s.BeginRecording(1,false);Apply(s);var x=new float[512];s.PushWet(x,x,512,48000);s.Render(x,new float[512],512);Check(s.State().Waiting,"Wrong sample rate accepted");
            s.StopAll();Apply(s);s.ClearAll();Apply(s);Check(s.State().CycleFrames==0 && s.State().Tracks.All(t=>t.Frames==0),"Clear all failed");
        });
        test("Looper sample partition invariance headroom and allocation-free render and capture",()=>{
            var clips=Enumerable.Range(0,4).Select(_=>new LoopClip(Enumerable.Repeat(.6f,4096).ToArray(),2048,VolumeDb:6)).ToArray();
            var snapshot=new LoopSnapshot(8000,clips,6);float[] Render(int block){var s=FourTrackLooper.FromSnapshot(snapshot);s.PlayAll();var output=new float[8192];var l=new float[128];var r=new float[128];for(int at=0;at<output.Length;at+=block){int count=Math.Min(block,output.Length-at);s.Render(l,r,count);Array.Copy(l,0,output,at,count);}Check(s.State().Clipped>0,"Mix limiter not reported");return output;}
            Check(Render(128).SequenceEqual(Render(73)),"Chunk boundaries changed playback");
            var session=FourTrackLooper.FromSnapshot(snapshot);session.PlayAll();var x=new float[128];var y=new float[128];for(int n=0;n<100;n++)session.Render(x,y,128);
            long before=GC.GetAllocatedBytesForCurrentThread();for(int n=0;n<1000;n++)session.Render(x,y,128);Check(GC.GetAllocatedBytesForCurrentThread()==before,"Render allocated managed memory");
        });
        test("Looper session roundtrip and WAV interoperability preserve data and settings",()=>{
            var s=new FourTrackLooper(8000,1);Record(s,0,1024,.2f,-.2f);s.SetVolume(0,-12);s.SetMuted(0,true);s.SetLoop(0,false);s.MasterDb=-9;
            string file=Path.Combine(scratch,"base.gdloop"),wav=Path.Combine(scratch,"base.wav"),mix=Path.Combine(scratch,"mix.wav");var snap=s.Snapshot();LoopFiles.SaveSession(file,snap);var loaded=LoopFiles.LoadSession(file);
            Check(loaded.SampleRate==snap.SampleRate && loaded.MasterDb==snap.MasterDb && loaded.CycleFrames==snap.CycleFrames && loaded.Tracks[0].VolumeDb==-12 && loaded.Tracks[0].Muted && !loaded.Tracks[0].Loop && loaded.Tracks[0].Samples.SequenceEqual(snap.Tracks[0].Samples),"Session changed");
            LoopFiles.ExportTrack(wav,loaded,0);using var reader=new WaveFileReader(wav);Check(reader.WaveFormat.SampleRate==8000 && reader.WaveFormat.Channels==2 && reader.Length==1024*8,"WAV format");
            LoopFiles.ExportMix(mix,loaded);using var mixed=new WaveFileReader(mix);Check(mixed.Length==reader.Length,"Mix export duration");
            File.WriteAllText(file,"not a zip");bool rejected=false;try{LoopFiles.LoadSession(file);}catch{rejected=true;}Check(rejected,"Invalid session accepted");
        });
        test("Looper small capture packets prime sync recording without starvation and allocate no hot memory",()=>{
            var s=new FourTrackLooper(8000,10);Record(s,0,2048,.1f,.1f);s.BeginRecording(1,true);Apply(s);
            var x=Enumerable.Repeat(.2f,128).ToArray();var l=new float[128];var r=new float[128];
            for(int n=0;n<50;n++){s.PushWet(x,x,128,8000);s.Render(l,r,128);}
            Check(!s.RecordingRequested && s.State().Tracks[1].Frames==2048 && s.State().InputMissing==0,"Small packet sync stalled or lost frames");
            s.BeginRecording(2,false);Apply(s);for(int n=0;n<10;n++){s.PushWet(x,x,128,8000);s.Render(l,r,128);}
            long before=GC.GetAllocatedBytesForCurrentThread();for(int n=0;n<300;n++){s.PushWet(x,x,128,8000);s.Render(l,r,128);}Check(GC.GetAllocatedBytesForCurrentThread()==before,"Capture/render allocated");
        });
        test("Looper malformed metadata and oversized session tracks reject before audio allocation",()=>{
            string path=Path.Combine(scratch,"invalid-session.gdloop");
            foreach(string metadata in new[]{"{\"Version\":99,\"SampleRate\":48000,\"Tracks\":[]}","{\"Version\":1,\"SampleRate\":48000,\"Tracks\":[{\"Frames\":2147483647},null,null,null]}"}){
                using(var zip=System.IO.Compression.ZipFile.Open(path,System.IO.Compression.ZipArchiveMode.Create)){using(var stream=zip.CreateEntry("session.json").Open())using(var writer=new StreamWriter(stream))writer.Write(metadata);for(int i=0;i<4;i++)zip.CreateEntry($"track{i+1}.wav");}
                bool rejected=false;try{LoopFiles.LoadSession(path);}catch(InvalidDataException){rejected=true;}Check(rejected,"Invalid session accepted");File.Delete(path);
            }
        });
    }
}
