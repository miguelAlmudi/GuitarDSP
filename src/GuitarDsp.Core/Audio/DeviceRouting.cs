namespace GuitarDsp.Core.Audio;

/// <summary>Offer a unique physical match; never change a Windows default or guess among duplicates.</summary>
public static class DeviceRouting
{
    private static bool HasContainer(string? id)=>Guid.TryParse(id,out var g) && g!=Guid.Empty &&
        g!=new Guid("00000000-0000-0000-ffff-ffffffffffff"); // Shared system-container placeholder, not a physical pairing.
    public static DeviceChoice? MatchingOutput(DeviceChoice input,IReadOnlyList<DeviceChoice> outputs)
    {
        if(HasContainer(input.ContainerId)) {
            var matches=outputs.Where(o=>HasContainer(o.ContainerId) && Guid.Parse(o.ContainerId!)==Guid.Parse(input.ContainerId!)).ToArray();
            if(matches.Length>0)return matches.Length==1?matches[0]:null;
        }
        if(string.IsNullOrWhiteSpace(input.InterfaceName))return null;
        var named=outputs.Where(o=>!string.IsNullOrWhiteSpace(o.InterfaceName) &&
            string.Equals(o.InterfaceName,input.InterfaceName,StringComparison.OrdinalIgnoreCase) &&
            !(HasContainer(input.ContainerId) && HasContainer(o.ContainerId))).ToArray();
        return named.Length==1?named[0]:null;
    }
    public static string PeriodDescription(DeviceChoice device)=>device.MinPeriodFrames>0
        ? $"mín {device.MinPeriodFrames} frames ({1000.0*device.MinPeriodFrames/device.SampleRate:0.##} ms); padrão {device.DefaultPeriodFrames}; máx {device.MaxPeriodFrames}; passo {device.PeriodStepFrames}"
        : "período disponível ao iniciar (consulta IAudioClient3 indisponível)";
}
