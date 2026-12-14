using ConfigMind.Infrastructure.FileSystem;

namespace ConfigMind.UnitTests.Infrastructure;

public sealed class SafeFileReaderTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Fact]
    public void Reads_utf8_with_and_without_bom()
    {
        var withBom = _temp.Combine("bom.txt");
        File.WriteAllText(withBom, "Привет", new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        var withoutBom = _temp.WriteFile("Привет", "plain.txt");

        Assert.Equal("Привет", SafeFileReader.ReadText(withBom, 1024));
        Assert.Equal("Привет", SafeFileReader.ReadText(withoutBom, 1024));
    }

    [Fact]
    public void Refuses_files_over_the_limit()
    {
        var path = _temp.WriteFile(new string('x', 100), "big.txt");

        var ex = Assert.Throws<FileTooLargeException>(() => SafeFileReader.ReadText(path, 99));

        Assert.Equal(100, ex.ActualBytes);
    }

    [Fact]
    public void Reads_a_file_another_process_has_open_for_writing()
    {
        var path = _temp.WriteFile("data", "locked.txt");
        using var writer = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        Assert.Equal("data", SafeFileReader.ReadText(path, 1024));
    }

    public void Dispose() => _temp.Dispose();
}
