using ConfigMind.Application.Configuration;

namespace ConfigMind.Infrastructure.Configuration;

/// <summary>Reads the first bytes of a file with shared, read-only access.</summary>
public sealed class FileHeadReader : IFileHeadReader
{
    public byte[] ReadHead(string path, int maxBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxBytes, 1);

        using var stream = new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            BufferSize = 0,
        });

        var buffer = new byte[Math.Min(maxBytes, Math.Max(0, stream.Length))];
        var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return read == buffer.Length ? buffer : buffer[..read];
    }
}
