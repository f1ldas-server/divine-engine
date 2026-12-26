namespace Divine.Engine;

internal static class AtomicFile
{
    // Keep the temporary file beside the destination so replacement stays on one filesystem.
    internal static void Write(string path, Action<Stream> write)
    {
        string directory = Path.GetDirectoryName(path)
            ?? throw new InvalidOperationException("The file path has no parent directory.");
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory,
            $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 4096, FileOptions.WriteThrough))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}
