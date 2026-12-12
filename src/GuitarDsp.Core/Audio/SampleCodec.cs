using System.Buffers.Binary;
using NAudio.Wave;

namespace GuitarDsp.Core.Audio;

public sealed class SampleCodec
{
    private static readonly Guid FloatSub = new("00000003-0000-0010-8000-00aa00389b71");
    private static readonly Guid PcmSub = new("00000001-0000-0010-8000-00aa00389b71");
    public int Bytes { get; }
    public bool IsFloat { get; }
    public SampleCodec(WaveFormat format)
    {
        IsFloat = format.Encoding == WaveFormatEncoding.IeeeFloat || format is WaveFormatExtensible e && e.SubFormat == FloatSub;
        bool pcm = format.Encoding == WaveFormatEncoding.Pcm || format is WaveFormatExtensible x && x.SubFormat == PcmSub;
        Bytes = format.BitsPerSample / 8;
        if ((!IsFloat && !pcm) || (IsFloat && Bytes != 4) || (!IsFloat && Bytes is not (2 or 3 or 4)) ||
            format.BlockAlign != Bytes * format.Channels)
            throw new NotSupportedException("Formato do dispositivo: use PCM 16/24/32 bits ou float32 no Windows.");
    }
    public float Read(ReadOnlySpan<byte> data)
    {
        float result;
        if (IsFloat) result = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(data));
        else result = Bytes switch {
            2 => BinaryPrimitives.ReadInt16LittleEndian(data) / 32768f,
            3 => ((data[0] | data[1] << 8 | data[2] << 16) << 8 >> 8) / 8388608f,
            _ => BinaryPrimitives.ReadInt32LittleEndian(data) / 2147483648f
        };
        return float.IsFinite(result) ? result : 0;
    }
    public void Write(Span<byte> data, float value)
    {
        value = float.IsFinite(value) ? Math.Clamp(value, -.98f, .98f) : 0;
        if (IsFloat) BinaryPrimitives.WriteInt32LittleEndian(data, BitConverter.SingleToInt32Bits(value));
        else if (Bytes == 2) BinaryPrimitives.WriteInt16LittleEndian(data, (short)(value * 32767));
        else if (Bytes == 3) {
            int v = (int)(value * 8388607); data[0] = (byte)v; data[1] = (byte)(v >> 8); data[2] = (byte)(v >> 16);
        }
        else BinaryPrimitives.WriteInt32LittleEndian(data, (int)(value * 2147483647.0));
    }
}
