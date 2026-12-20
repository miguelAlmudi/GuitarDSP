using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace GuitarDsp.Core.Looping;

public static class LoopFiles
{
    private sealed record TrackInfo(int Frames,bool Loop,bool Muted,float VolumeDb);
    private sealed record Info(int Version,int SampleRate,float MasterDb,TrackInfo[] Tracks,int CycleFrames=0);
    private static void Validate(LoopSnapshot snapshot)
    {
        if(snapshot.SampleRate is <8000 or >96000 || snapshot.Tracks.Length!=4 || snapshot.CycleFrames<0 || snapshot.CycleFrames>snapshot.SampleRate*60 || !float.IsFinite(snapshot.MasterDb) || snapshot.MasterDb is < -60 or >6)throw new InvalidDataException("Sessão de looper inválida.");
        foreach(var track in snapshot.Tracks)if(track.Frames<0 || track.Frames>snapshot.SampleRate*60 || track.Samples.Length!=track.Frames*2 || !float.IsFinite(track.VolumeDb) || track.VolumeDb is < -60 or >6 || track.Samples.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Pista de looper inválida.");
    }
    private static void AtomicWrite(string path,Action<Stream> write)
    {
        string target=Path.GetFullPath(path),temporary=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){write(stream);stream.Flush(true);}File.Move(temporary,target,true);}
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    public static void SaveSession(string path,LoopSnapshot snapshot)
    {
        Validate(snapshot);AtomicWrite(path,stream=>{
            using var zip=new ZipArchive(stream,ZipArchiveMode.Create,true);
            var info=new Info(1,snapshot.SampleRate,snapshot.MasterDb,snapshot.Tracks.Select(t=>new TrackInfo(t.Frames,t.Loop,t.Muted,t.VolumeDb)).ToArray(),snapshot.CycleFrames);
            using(var metadata=zip.CreateEntry("session.json").Open())JsonSerializer.Serialize(metadata,info);
            for(int i=0;i<4;i++){using var entry=zip.CreateEntry($"track{i+1}.wav",CompressionLevel.Fastest).Open();WriteWave(entry,snapshot.SampleRate,snapshot.Tracks[i].Samples);}
        });
    }
    public static LoopSnapshot LoadSession(string path)
    {
        using var zip=ZipFile.OpenRead(path);
        if(zip.Entries.Count!=5 || zip.Entries.Select(e=>e.FullName).Distinct(StringComparer.Ordinal).Count()!=5)throw new InvalidDataException("Sessão deve conter quatro pistas e metadados.");
        var metadata=zip.GetEntry("session.json") ?? throw new InvalidDataException("Metadados ausentes.");
        if(metadata.Length>16384)throw new InvalidDataException("Metadados muito grandes.");
        Info info;using(var stream=metadata.Open())info=JsonSerializer.Deserialize<Info>(stream) ?? throw new InvalidDataException("Metadados inválidos.");
        if(info.Version!=1 || info.SampleRate is <8000 or >96000 || info.Tracks is not {Length:4})throw new InvalidDataException("Formato de sessão incompatível.");
        if(info.CycleFrames<0 || info.CycleFrames>info.SampleRate*60 || !float.IsFinite(info.MasterDb) || info.MasterDb is <-60 or >6 ||
            info.Tracks.Any(t=>t is null || t.Frames<0 || t.Frames>info.SampleRate*60 || !float.IsFinite(t.VolumeDb) || t.VolumeDb is <-60 or >6))throw new InvalidDataException("Metadados de áudio inválidos.");
        var tracks=new LoopClip[4];
        for(int i=0;i<4;i++){
            var t=info.Tracks[i];if(t is null || t.Frames<0 || t.Frames>info.SampleRate*60)throw new InvalidDataException("Duração de pista inválida.");
            var entry=zip.GetEntry($"track{i+1}.wav") ?? throw new InvalidDataException("Pista ausente.");
            if(entry.Length!=58L+t.Frames*8L)throw new InvalidDataException("Tamanho de WAV inválido.");
            using var stream=entry.Open();using var reader=new BinaryReader(stream,Encoding.ASCII);
            string Four()=>Encoding.ASCII.GetString(reader.ReadBytes(4));
            if(Four()!="RIFF" || reader.ReadUInt32()!=50+t.Frames*8 || Four()!="WAVE" || Four()!="fmt " || reader.ReadUInt32()!=18 || reader.ReadUInt16()!=3 || reader.ReadUInt16()!=2 || reader.ReadUInt32()!=info.SampleRate || reader.ReadUInt32()!=info.SampleRate*8 || reader.ReadUInt16()!=8 || reader.ReadUInt16()!=32 || reader.ReadUInt16()!=0 || Four()!="fact" || reader.ReadUInt32()!=4 || reader.ReadUInt32()!=t.Frames || Four()!="data" || reader.ReadUInt32()!=t.Frames*8)throw new InvalidDataException("WAV da sessão incompatível.");
            var samples=new float[t.Frames*2];for(int n=0;n<samples.Length;n++){samples[n]=reader.ReadSingle();if(!float.IsFinite(samples[n]))throw new InvalidDataException("Áudio não finito.");}
            tracks[i]=new(samples,t.Frames,t.Loop,t.Muted,t.VolumeDb);
        }
        var snapshot=new LoopSnapshot(info.SampleRate,tracks,info.MasterDb,info.CycleFrames);Validate(snapshot);return snapshot;
    }
    private static void Header(BinaryWriter writer,int rate,int frames)
    {
        void Four(string value)=>writer.Write(Encoding.ASCII.GetBytes(value));
        Four("RIFF");writer.Write(50+frames*8);Four("WAVE");Four("fmt ");writer.Write(18);writer.Write((ushort)3);writer.Write((ushort)2);writer.Write(rate);writer.Write(rate*8);writer.Write((ushort)8);writer.Write((ushort)32);writer.Write((ushort)0);
        Four("fact");writer.Write(4);writer.Write(frames);Four("data");writer.Write(frames*8);
    }
    private static void WriteWave(Stream stream,int rate,float[] samples)
    {
        using var writer=new BinaryWriter(stream,Encoding.ASCII,true);Header(writer,rate,samples.Length/2);foreach(float sample in samples)writer.Write(sample);
    }
    public static void ExportTrack(string path,LoopSnapshot snapshot,int index)
    {
        Validate(snapshot);if(index is <0 or >3)throw new ArgumentOutOfRangeException(nameof(index));AtomicWrite(path,s=>WriteWave(s,snapshot.SampleRate,snapshot.Tracks[index].Samples));
    }
    public static void ExportMix(string path,LoopSnapshot snapshot)
    {
        Validate(snapshot);int frames=snapshot.Tracks.Max(t=>t.Frames);if(frames==0)throw new InvalidOperationException("Nenhuma pista gravada.");
        var mixer=FourTrackLooper.FromSnapshot(snapshot);mixer.PlayAll();var left=new float[128];var right=new float[128];
        AtomicWrite(path,stream=>{using var writer=new BinaryWriter(stream,Encoding.ASCII,true);Header(writer,snapshot.SampleRate,frames);
            for(int at=0;at<frames;at+=128){int count=Math.Min(128,frames-at);mixer.Render(left,right,count);for(int n=0;n<count;n++){writer.Write(left[n]);writer.Write(right[n]);}}
        });
    }
}
