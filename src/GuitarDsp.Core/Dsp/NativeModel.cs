using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GuitarDsp.Core.Dsp;

public sealed class NativeModel : SafeHandleZeroOrMinusOneIsInvalid
{
    private NativeModel() : base(true) { }
    public double ExpectedRate => Native.gd_expected_rate(this);
    public int OutputChannels => Native.gd_output_channels(this);
    public static uint BeginAudioThread()
    {
        VerifyAbi(); return Native.gd_begin_audio_thread();
    }
    public static void EndAudioThread(uint previous) => Native.gd_end_audio_thread(previous);
    private static void VerifyAbi()
    {
        if (Native.gd_abi_version() != 2) throw new InvalidOperationException("Versão da DLL NAM incompatível: este app exige ABI 2. Extraia o pacote completo.");
    }

    public static NativeModel Open(string path, int sampleRate, int maxBlock, bool cabinet)
    {
        VerifyAbi();
        var error = new byte[2048];
        var pointer = Native.gd_open(path, sampleRate, maxBlock, cabinet ? 1 : 0, error, error.Length);
        if (pointer == IntPtr.Zero)
            throw new InvalidDataException(System.Text.Encoding.UTF8.GetString(error).TrimEnd('\0'));
        var result = new NativeModel(); result.SetHandle(pointer); return result;
    }

    public unsafe void Process(float[] input, float[] left, float[] right, int count)
    {
        if (count < 0 || count > input.Length || count > left.Length || count > right.Length)
            throw new ArgumentOutOfRangeException(nameof(count));
        fixed (float* i = input, l = left, r = right)
            if (Native.gd_process(this, i, l, r, count) != 0)
                throw new InvalidOperationException("Falha no processamento NAM. Monitoramento interrompido.");
    }

    protected override bool ReleaseHandle() { Native.gd_close(handle); return true; }

    private static class Native
    {
        private const string Dll = "GuitarDsp.Native.dll";
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int gd_abi_version();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern uint gd_begin_audio_thread();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern void gd_end_audio_thread(uint previous);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        internal static extern IntPtr gd_open(string path, double rate, int block, int cab, byte[] error, int size);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern void gd_close(IntPtr model);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern double gd_expected_rate(NativeModel model);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern int gd_output_channels(NativeModel model);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] internal static extern unsafe int gd_process(NativeModel model, float* input, float* left, float* right, int frames);
    }
}
