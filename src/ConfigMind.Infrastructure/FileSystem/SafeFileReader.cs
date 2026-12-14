using System.Text;

namespace ConfigMind.Infrastructure.FileSystem;

/// <summary>
/// Reads small text files without ever blocking or changing them:
/// read-only access, sharing with writers, and a size limit checked before reading.
/// </summary>
public static class SafeFileReader
{
    public static string ReadText(string path, long maxBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxBytes, 1);

        using var stream = new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            Options = FileOptions.SequentialScan,
        });

        if (stream.Length > maxBytes)
        {
            throw new FileTooLargeException(path, stream.Length, maxBytes);
        }

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}

public sealed class FileTooLargeException : IOException
{
    public FileTooLargeException()
    {
    }

    public FileTooLargeException(string message)
        : base(message)
    {
    }

    public FileTooLargeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public FileTooLargeException(string path, long actualBytes, long maxBytes)
        : base($"The file is {actualBytes:N0} bytes; the limit is {maxBytes:N0} bytes.")
    {
        FilePath = path;
        ActualBytes = actualBytes;
        MaxBytes = maxBytes;
    }

    public string? FilePath { get; }

    public long ActualBytes { get; }

    public long MaxBytes { get; }
}
