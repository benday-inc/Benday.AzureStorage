namespace Benday.AzureStorage.Queues;

/// <summary>
/// Non-generic configuration settings that govern how a typed queue client interacts with its queue,
/// including the queue name, poison queue naming, and retry threshold.
/// </summary>
public class TypedQueueOptions
{
    /// <summary>
    /// Gets or sets the name of the queue to send to and receive from.
    /// </summary>
    public string QueueName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the suffix appended to <see cref="QueueName"/> to form the poison queue name.
    /// </summary>
    public string PoisonQueueSuffix { get; set; } = "-poison";

    /// <summary>
    /// Gets or sets the dequeue count at which a message is considered poison and moved to the poison queue.
    /// </summary>
    public int MaxDequeueCount { get; set; } = 5;

    /// <summary>
    /// Gets or sets a value indicating whether the queue should be created if it does not already exist.
    /// </summary>
    public bool CreateIfNotExists { get; set; } = true;
}

/// <summary>
/// Strongly typed configuration settings for a <see cref="TypedQueueClient{T}"/>, extending
/// <see cref="TypedQueueOptions"/> with a callback invoked when a message is moved to the poison queue.
/// </summary>
/// <typeparam name="T">The reference type of the queue message body.</typeparam>
public class TypedQueueOptions<T> : TypedQueueOptions where T : class
{
    /// <summary>
    /// Gets or sets an optional asynchronous callback invoked after a message is moved to the poison queue.
    /// </summary>
    public Func<TypedQueueMessage<T>, Task>? OnPoisonMessage { get; set; }

    /// <summary>
    /// Initializes a new, empty instance of the <see cref="TypedQueueOptions{T}"/> class.
    /// </summary>
    public TypedQueueOptions() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="TypedQueueOptions{T}"/> class by copying the
    /// base settings from an existing <see cref="TypedQueueOptions"/> instance.
    /// </summary>
    /// <param name="source">The options instance whose base settings are copied.</param>
    public TypedQueueOptions(TypedQueueOptions source)
    {
        QueueName = source.QueueName;
        PoisonQueueSuffix = source.PoisonQueueSuffix;
        MaxDequeueCount = source.MaxDequeueCount;
        CreateIfNotExists = source.CreateIfNotExists;
    }
}
