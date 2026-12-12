namespace GuitarDsp.Core.Audio;

/// <summary>Control-thread logging only; never write files from the audio callback.</summary>
public static class SessionLog
{
    public static void Write(string root, string message)
    {
        try {
            var directory = Path.Combine(root, "Logs"); Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "audio-" + DateTime.Now.ToString("yyyyMMdd") + ".log"),
                DateTimeOffset.Now.ToString("O") + " " + message + Environment.NewLine);
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* Logging cannot stop monitoring. */ }
    }
}
