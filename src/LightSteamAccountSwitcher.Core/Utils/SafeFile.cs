using System.Text;

namespace LightSteamAccountSwitcher.Core.Utils;

/// <summary>
/// Crash-safe file writes: content goes to a temporary file in the same directory,
/// is flushed to disk, and only then atomically replaces the target.
/// A partially written target file is therefore never observable.
/// </summary>
public static class SafeFile
{
    public const string BackupExtension = ".lsas.bak";

    private const string TempExtension = ".lsas.tmp";

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Atomically replaces <paramref name="path"/> with <paramref name="content"/>.
    /// When <paramref name="keepBackup"/> is set, the previous version of the file is kept
    /// next to it as <c>&lt;name&gt;.lsas.bak</c>.
    /// </summary>
    public static async Task WriteAllText(string path, string content, bool keepBackup, CancellationToken cancellationToken)
    {
        var tempPath = path + TempExtension;

        try
        {
            var bytes = Utf8NoBom.GetBytes(content);
            await using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None,
                             bufferSize: 4096, FileOptions.Asynchronous))
            {
                await stream.WriteAsync(bytes, cancellationToken);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(path))
            {
                var backupPath = keepBackup ? path + BackupExtension : null;
                File.Replace(tempPath, path, backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, path);
            }
        }
        finally
        {
            TryDelete(tempPath);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"Could not delete temporary file {path}: {ex.Message}");
        }
    }
}
