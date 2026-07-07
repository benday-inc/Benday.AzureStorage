namespace Benday.AzureStorage.Queues;

/// <summary>
/// Non-generic settings that govern how a <see cref="TypedQueueListener{T}"/> polls its queue,
/// times out receives, emits heartbeat logging, and drains messages during a single run.
/// </summary>
public class TypedQueueListenerOptions
{
    /// <summary>
    /// Gets or sets how long the listener waits before polling again after finding the queue empty.
    /// Defaults to 10 seconds.
    /// </summary>
    public TimeSpan PollingIntervalWhenEmpty { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Gets or sets how long the listener waits before polling again after handling a message.
    /// A short delay yields backpressure while still draining a busy queue. Defaults to 250 milliseconds.
    /// </summary>
    public TimeSpan PollingIntervalWhenActive { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Gets or sets how long a received message stays invisible to other consumers while it is being
    /// handled. Should exceed the expected handler duration. Defaults to 90 seconds.
    /// </summary>
    public TimeSpan VisibilityTimeout { get; set; } = TimeSpan.FromSeconds(90);

    /// <summary>
    /// Gets or sets the minimum interval between "still running" heartbeat log entries emitted by the
    /// continuous listener loop. Set to <see cref="TimeSpan.Zero"/> or less to disable. Defaults to 60 seconds.
    /// </summary>
    public TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Gets or sets a value indicating whether a single <see cref="TypedQueueListener{T}.RunOnceAsync"/>
    /// call keeps processing until the queue is empty. When false (the default), <c>RunOnceAsync</c> handles
    /// at most one message per call, which keeps each invocation isolated — useful when every message should
    /// start in a fresh process or container instance (for example, an Azure Container Apps job triggered per
    /// message). This setting does not affect the continuous background loop.
    /// </summary>
    public bool DrainUntilEmpty { get; set; } = false;
}

/// <summary>
/// Strongly typed listener settings for a specific message type, used to resolve distinct options
/// per <typeparamref name="T"/> from dependency injection.
/// </summary>
/// <typeparam name="T">The reference type of the queue message body.</typeparam>
public class TypedQueueListenerOptions<T> : TypedQueueListenerOptions where T : class
{
    /// <summary>
    /// Initializes a new, empty instance of the <see cref="TypedQueueListenerOptions{T}"/> class.
    /// </summary>
    public TypedQueueListenerOptions() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="TypedQueueListenerOptions{T}"/> class by copying
    /// the settings from an existing <see cref="TypedQueueListenerOptions"/> instance.
    /// </summary>
    /// <param name="source">The options instance whose settings are copied.</param>
    public TypedQueueListenerOptions(TypedQueueListenerOptions source)
    {
        PollingIntervalWhenEmpty = source.PollingIntervalWhenEmpty;
        PollingIntervalWhenActive = source.PollingIntervalWhenActive;
        VisibilityTimeout = source.VisibilityTimeout;
        HeartbeatInterval = source.HeartbeatInterval;
        DrainUntilEmpty = source.DrainUntilEmpty;
    }
}
