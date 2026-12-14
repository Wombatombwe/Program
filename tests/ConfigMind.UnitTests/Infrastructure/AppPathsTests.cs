using ConfigMind.Infrastructure;

namespace ConfigMind.UnitTests.Infrastructure;

public sealed class AppPathsTests
{
    [Fact]
    public void Log_directory_is_inside_the_data_directory()
    {
        var root = Path.Combine(Path.GetTempPath(), "ConfigMindTests", Guid.NewGuid().ToString("N"));

        var paths = new AppPaths(root);

        Assert.Equal(Path.GetFullPath(root), paths.DataDirectory);
        Assert.Equal(Path.Combine(paths.DataDirectory, "logs"), paths.LogDirectory);
    }

    [Theory]
    [InlineData("relative/folder")]
    [InlineData("ConfigMind")]
    public void Relative_paths_are_rejected(string path) =>
        Assert.Throws<ArgumentException>(() => new AppPaths(path));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_paths_are_rejected(string path) =>
        Assert.Throws<ArgumentException>(() => new AppPaths(path));

    [Fact]
    public void Dot_segments_are_normalised_so_the_path_cannot_point_elsewhere()
    {
        var root = Path.Combine(Path.GetTempPath(), "ConfigMindTests", "a", "..", "b");

        var paths = new AppPaths(root);

        Assert.DoesNotContain("..", paths.DataDirectory, StringComparison.Ordinal);
        Assert.EndsWith(Path.Combine("ConfigMindTests", "b"), paths.DataDirectory, StringComparison.Ordinal);
    }

    [Fact]
    public void ForCurrentUser_uses_the_ConfigMind_folder()
    {
        var paths = AppPaths.ForCurrentUser();

        Assert.Equal(AppPaths.ApplicationFolderName, Path.GetFileName(paths.DataDirectory));
        Assert.True(Path.IsPathFullyQualified(paths.DataDirectory));
    }
}
