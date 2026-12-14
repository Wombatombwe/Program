using ConfigMind.Application.Diagnostics;

namespace ConfigMind.UnitTests.Application;

public sealed class DiagnosticsServiceTests
{
    private sealed class StubEnvironment : ISystemEnvironment
    {
        public string ApplicationVersion => "1.2.3";
        public string RuntimeDescription => ".NET 10.0.0";
        public string OperatingSystemDescription => "Windows 11";
        public string ProcessArchitecture => "X64";
        public string DataDirectory => @"C:\Users\Player\AppData\Local\ConfigMind";
        public string LogDirectory => @"C:\Users\Player\AppData\Local\ConfigMind\logs";
    }

    [Fact]
    public void GetSnapshot_combines_environment_errors_and_capture_time()
    {
        var now = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        var clock = new FakeTimeProvider(now);
        var journal = new ErrorJournal(clock);
        journal.Record(new InvalidOperationException("broken"), "UI");
        var service = new DiagnosticsService(new StubEnvironment(), journal, clock);

        var snapshot = service.GetSnapshot();

        Assert.Equal(now, snapshot.CapturedAt);
        Assert.Equal("1.2.3", snapshot.ApplicationVersion);
        Assert.Equal(".NET 10.0.0", snapshot.RuntimeDescription);
        Assert.Equal("Windows 11", snapshot.OperatingSystemDescription);
        Assert.Equal("X64", snapshot.ProcessArchitecture);
        Assert.Equal(@"C:\Users\Player\AppData\Local\ConfigMind", snapshot.DataDirectory);
        Assert.Equal(@"C:\Users\Player\AppData\Local\ConfigMind\logs", snapshot.LogDirectory);
        Assert.Equal("broken", Assert.Single(snapshot.RecentErrors).Message);
    }

    [Fact]
    public void GetSnapshot_reports_no_errors_when_none_were_recorded()
    {
        var service = new DiagnosticsService(new StubEnvironment(), new ErrorJournal(TimeProvider.System), TimeProvider.System);

        Assert.Empty(service.GetSnapshot().RecentErrors);
    }
}
