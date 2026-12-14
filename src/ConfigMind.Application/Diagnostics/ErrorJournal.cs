namespace ConfigMind.Application.Diagnostics;

/// <summary>
/// Thread-safe, bounded in-memory journal of unhandled errors.
/// Errors can arrive from the UI thread, the thread pool and the finalizer thread at the same time.
/// </summary>
public sealed class ErrorJournal : IErrorJournal
{
    public const int DefaultCapacity = 50;

    private readonly Lock _gate = new();
    private readonly LinkedList<ErrorRecord> _records = new();
    private readonly TimeProvider _timeProvider;

    public ErrorJournal(TimeProvider timeProvider)
        : this(timeProvider, DefaultCapacity)
    {
    }

    public ErrorJournal(TimeProvider timeProvider, int capacity)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _timeProvider = timeProvider;
        Capacity = capacity;
    }

    public int Capacity { get; }

    public ErrorRecord Record(Exception exception, string source)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        var record = new ErrorRecord(
            _timeProvider.GetUtcNow(),
            source,
            exception.GetType().FullName ?? exception.GetType().Name,
            exception.Message);

        lock (_gate)
        {
            _records.AddFirst(record);
            while (_records.Count > Capacity)
            {
                _records.RemoveLast();
            }
        }

        return record;
    }

    public IReadOnlyList<ErrorRecord> GetRecent()
    {
        lock (_gate)
        {
            return [.. _records];
        }
    }
}
