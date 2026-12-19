using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GuitarDsp.Core.Dsp;

public sealed class NativePitch : SafeHandleZeroOrMinusOneIsInvalid
{
    private NativePitch():base(true){}
    public int LatencySamples=>Api.gp_latency(this);
    public static NativePitch Open(int window,int synthesis,bool fastResponse=false)
        => OpenProfile(window,synthesis,fastResponse?1:0);
    public static NativePitch OpenProfile(int window,int synthesis,int response)
    {
        if(Api.gp_abi_version()!=3)throw new InvalidOperationException("DLL de pitch incompatível. Extraia o aplicativo completo.");
        var error=new byte[1024];var pointer=Api.gp_open_profile(window,synthesis,response,error,error.Length);
        if(pointer==IntPtr.Zero)throw new InvalidDataException(System.Text.Encoding.UTF8.GetString(error).TrimEnd('\0'));
        var result=new NativePitch();result.SetHandle(pointer);return result;
    }
    public void Reset(){if(Api.gp_reset(this)!=0)throw new InvalidOperationException("Falha ao reiniciar o pitch.");}
    public unsafe void Process(float[] input,float[] output,int count,float semitones)
    {
        if(count<0 || count>input.Length || count>output.Length)throw new ArgumentOutOfRangeException(nameof(count));
        fixed(float* i=input,o=output)if(Api.gp_process(this,i,o,count,semitones)!=0)throw new InvalidOperationException("Falha no processamento de pitch.");
    }
    protected override bool ReleaseHandle(){Api.gp_close(handle);return true;}
    public unsafe void ProcessVoices(float[] input,float[] output,int count,float[] semitones,float[] gains)
    {
        if(count<0 || count>input.Length || count>output.Length || semitones.Length<4 || gains.Length<4)throw new ArgumentOutOfRangeException(nameof(count));
        fixed(float* i=input,o=output,s=semitones,g=gains)if(Api.gp_rack(this,i,o,count,s,g)!=0)throw new InvalidOperationException("Falha no processamento das vozes de pitch.");
    }
    private static class Api
    {
        private const string Dll="GuitarDsp.Pitch.dll";
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]internal static extern int gp_abi_version();
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]internal static extern IntPtr gp_open_profile(int window,int synthesis,int response,byte[] error,int size);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]internal static extern void gp_close(IntPtr p);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]internal static extern int gp_latency(NativePitch p);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]internal static extern int gp_reset(NativePitch p);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]internal static extern unsafe int gp_process(NativePitch p,float* input,float* output,int count,float semitones);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]internal static extern unsafe int gp_rack(NativePitch p,float* input,float* output,int count,float* semitones,float* gains);
    }
}
