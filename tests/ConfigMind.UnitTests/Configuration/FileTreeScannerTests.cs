using ConfigMind.Application.Configuration;
using ConfigMind.Domain.Configuration;
using ConfigMind.Infrastructure.Configuration;

namespace ConfigMind.UnitTests.Configuration;

public sealed class FileTreeScannerTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly FileTreeScanner _scanner = new();

    private List<ScannedFile> Scan(string root, int depth, FileTreeScanStatistics stats, FileTreeScanLimits? limits = null) =>
        [.. _scanner.Enumerate(new ScanLocation(root, ScanLocationKind.GameDirectory, depth, "test"), limits ?? new(), stats, new ScanVisitLog(), TestContext.Current.CancellationToken)];

    [Fact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void Counts_folders_it_cannot_open()
    {
        // Permissions cannot deny root, and Windows has no Unix file modes.
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.UserName == "root", "Needs a non-root Unix user to deny access.");

        var root = _temp.CreateDirectory("game");
        var locked = _temp.CreateDirectory("game", "locked");
        _temp.WriteFile("a", "game", "locked", "hidden.ini");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            var stats = new FileTreeScanStatistics();
            Scan(root, depth: 3, stats);

            Assert.Equal(1, stats.InaccessibleDirectories);
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void Respects_the_depth_limit()
    {
        var root = _temp.CreateDirectory("game");
        _temp.WriteFile("a", "game", "top.ini");
        _temp.WriteFile("a", "game", "one", "level1.ini");
        _temp.WriteFile("a", "game", "one", "two", "level2.ini");

        var files = Scan(root, depth: 1, new FileTreeScanStatistics());

        Assert.Equal(["level1.ini", "top.ini"], files.Select(f => f.FileName).Order());
    }

    [Fact]
    public void Skips_service_folders_and_large_files()
    {
        var root = _temp.CreateDirectory("game");
        _temp.WriteFile("a", "game", "ShaderCache", "cache.ini");
        _temp.WriteFile("a", "game", "Logs", "log.ini");
        _temp.WriteFile(new string('x', 2048), "game", "big.ini");
        _temp.WriteFile("a", "game", "small.ini");
        var stats = new FileTreeScanStatistics();

        var files = Scan(root, 5, stats, new FileTreeScanLimits { MaxFileSizeBytes = 1024 });

        Assert.Equal("small.ini", Assert.Single(files).FileName);
        Assert.Equal(2, stats.ExcludedDirectories);
        Assert.Equal(1, stats.LargeFilesSkipped);
    }

    [Fact]
    public void Does_not_follow_symbolic_links_out_of_the_root()
    {
        var outside = _temp.CreateDirectory("outside");
        _temp.WriteFile("secret", "outside", "private.ini");
        var root = _temp.CreateDirectory("game");
        _temp.WriteFile("a", "game", "real.ini");
        Directory.CreateSymbolicLink(Path.Combine(root, "link"), outside);
        File.CreateSymbolicLink(Path.Combine(root, "linked.ini"), Path.Combine(outside, "private.ini"));
        var stats = new FileTreeScanStatistics();

        var files = Scan(root, 5, stats);

        Assert.Equal("real.ini", Assert.Single(files).FileName);
        Assert.Equal(2, stats.ReparsePointsSkipped);
        Assert.All(files, f => Assert.StartsWith(root, f.Path, StringComparison.Ordinal));
    }

    [Fact]
    public void A_symbolic_link_loop_does_not_hang()
    {
        var root = _temp.CreateDirectory("game");
        Directory.CreateSymbolicLink(Path.Combine(root, "loop"), root);
        _temp.WriteFile("a", "game", "settings.ini");

        var files = Scan(root, 50, new FileTreeScanStatistics());

        Assert.Single(files);
    }

    [Fact]
    public void Stops_at_the_entry_limit_and_says_so()
    {
        var root = _temp.CreateDirectory("game");
        for (var i = 0; i < 20; i++)
        {
            _temp.WriteFile("a", "game", $"f{i}.ini");
        }

        var stats = new FileTreeScanStatistics();
        var files = Scan(root, 5, stats, new FileTreeScanLimits { MaxEntriesVisited = 5 });

        Assert.Equal(5, files.Count);
        Assert.NotNull(stats.LimitReached);
    }

    [Fact]
    public void Honours_cancellation()
    {
        var root = _temp.CreateDirectory("game");
        _temp.WriteFile("a", "game", "settings.ini");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            _scanner.Enumerate(new ScanLocation(root, ScanLocationKind.GameDirectory, 5, "test"), new(), new(), new ScanVisitLog(), cts.Token).ToList());
    }

    [Fact]
    public void A_missing_root_yields_nothing() =>
        Assert.Empty(Scan(_temp.Combine("nope"), 5, new FileTreeScanStatistics()));

    public void Dispose() => _temp.Dispose();
}
