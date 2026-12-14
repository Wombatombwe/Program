using ConfigMind.Application.Diagnostics;

namespace ConfigMind.UnitTests.Application;

public sealed class ErrorJournalTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Record_captures_type_message_source_and_time()
    {
        var journal = new ErrorJournal(new FakeTimeProvider(Start));

        var record = journal.Record(new InvalidOperationException("boom"), "UI");

        Assert.Equal(Start, record.Timestamp);
        Assert.Equal("UI", record.Source);
        Assert.Equal(typeof(InvalidOperationException).FullName, record.ExceptionType);
        Assert.Equal("boom", record.Message);
        Assert.Equal([record], journal.GetRecent());
    }

    [Fact]
    public void GetRecent_returns_newest_first()
    {
        var clock = new FakeTimeProvider(Start);
        var journal = new ErrorJournal(clock);

        journal.Record(new InvalidOperationException("first"), "UI");
        clock.Advance(TimeSpan.FromSeconds(1));
        journal.Record(new InvalidOperationException("second"), "Task");

        Assert.Equal(["second", "first"], journal.GetRecent().Select(r => r.Message));
    }

    [Fact]
    public void Record_drops_oldest_entries_beyond_capacity()
    {
        var journal = new ErrorJournal(new FakeTimeProvider(Start), capacity: 3);

        for (var i = 1; i <= 5; i++)
        {
            journal.Record(new InvalidOperationException($"error {i}"), "UI");
        }

        Assert.Equal(["error 5", "error 4", "error 3"], journal.GetRecent().Select(r => r.Message));
    }

    [Fact]
    public void GetRecent_returns_a_copy_that_later_records_do_not_change()
    {
        var journal = new ErrorJournal(new FakeTimeProvider(Start));
        journal.Record(new InvalidOperationException("one"), "UI");

        var snapshot = journal.GetRecent();
        journal.Record(new InvalidOperationException("two"), "UI");

        Assert.Single(snapshot);
    }

    [Fact]
    public void Concurrent_records_are_all_counted_up_to_capacity()
    {
        var journal = new ErrorJournal(new FakeTimeProvider(Start), capacity: 1_000);

        Parallel.For(0, 800, i => journal.Record(new InvalidOperationException($"e{i}"), "Task"));

        Assert.Equal(800, journal.GetRecent().Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_rejects_capacity_below_one(int capacity) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ErrorJournal(TimeProvider.System, capacity));

    [Fact]
    public void Record_rejects_missing_exception_or_source()
    {
        var journal = new ErrorJournal(TimeProvider.System);

        Assert.Throws<ArgumentNullException>(() => journal.Record(null!, "UI"));
        Assert.Throws<ArgumentException>(() => journal.Record(new InvalidOperationException(), " "));
    }
}
