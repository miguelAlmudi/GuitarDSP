using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;
using NAudio.Wave;

static class SendChecks
{
    public static void Run()
    {
        foreach(var (src,dst) in new[]{(44100,48000),(48000,44100),(48000,48000)}){
            var send=new WetSend(src,WaveFormat.CreateIeeeFloatWaveFormat(dst,2));
            var l=Enumerable.Repeat(.2f,src/100).ToArray();
            var r=Enumerable.Repeat(-.3f,src/100).ToArray();
            var output=new byte[dst/100*8];
            for(int n=0;n<400;n++){
                send.Push(l,r,l.Length);send.Read(output);
                if(n>8 && (Math.Abs(BitConverter.ToSingle(output,0)-.2f)>.0001 || Math.Abs(BitConverter.ToSingle(output,4)+.3f)>.0001))throw new Exception("Stereo send");
            }
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int n=0;n<100;n++){send.Push(l,r,l.Length);send.Read(output);}
            if(GC.GetAllocatedBytesForCurrentThread()!=before || send.Dropped!=0 || send.Rebuffers!=0)throw new Exception("Send stability");
            for(int n=0;n<100;n++)send.Push(l,r,l.Length);
            if(send.Dropped==0)throw new Exception("Bounded queue");
            for(int n=0;n<100;n++)send.Read(output);
            if(output.Any(b=>b!=0) || send.Rebuffers==0)throw new Exception("Stale output");
        }
        using var pitch=new PitchRack(48000);
        var wah=new WahPedal(48000);
        var x=new float[128];var y=new float[128];
        for(int n=0;n<20;n++){
            pitch.Process(x,y,128,new(true,12),new(true,-8),false,0,true,true,.5f,.25f);
            wah.Process(y,128,new(true),true,.75f);
        }
        if(pitch.CurrentUp!=6 || pitch.CurrentDrop!=-2 || wah.CurrentPosition!=.75f)throw new Exception("Expression position");
    }
}
