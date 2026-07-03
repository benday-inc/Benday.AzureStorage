namespace Benday.AzureStorage.Queues;

/// <summary>
/// Represents a message received from an Azure Storage queue with its payload deserialized to <typeparamref name="T"/>.
/// Carries the queue metadata required to complete, release, or move the message.
/// </summary>
/// <typeparam name="T">The reference type of the deserialized message body.</typeparam>
public class TypedQueueMessage<T> where T : class
{
    /// <summary>
    /// Gets or sets the unique identifier assigned to the message by the queue.
    /// </summary>
    public string MessageId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the pop receipt for the current receive operation, required to delete or update the message.
    /// </summary>
    public string PopReceipt { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the number of times this message has been dequeued, used for poison message detection.
    /// </summary>
    public long DequeueCount { get; set; }

    /// <summary>
    /// Gets or sets the time the message was inserted into the queue, if available.
    /// </summary>
    public DateTimeOffset? InsertedOn { get; set; }

    /// <summary>
    /// Gets or sets the deserialized message body, or null if deserialization produced no value.
    /// </summary>
    public T? Body { get; set; }

    /// <summary>
    /// Gets or sets the original Base64-encoded message text as stored in the queue,
    /// preserved so the message can be forwarded verbatim (for example, to the poison queue).
    /// </summary>
    public string RawMessageText { get; set; } = string.Empty;
}
