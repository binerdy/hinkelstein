namespace Hinkelstein.Core.Foundation.Storage;

internal static class SafeFile
{
    private const int Attempts = 12;

    // In one step, so a crash leaves either the old or the new content.
    public static void Replace(string path, ReadOnlySpan<byte> content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var draft = path + ".new";
        using (var stream = new FileStream(draft, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(content);
            stream.Flush(flushToDisk: true);
        }

        MovePatiently(draft, path);
    }

    // Virus scanners on Windows hold on to fresh files for a moment.
    private static void MovePatiently(string draft, string path)
    {
        var attempt = 1;
        while (true)
        {
            try
            {
                File.Move(draft, path, overwrite: true);
                return;
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or IOException && attempt < Attempts)
            {
                Thread.Sleep(attempt * 5);
                attempt++;
            }
        }
    }
}
