namespace Benday.AzureStorage.Queues;

/// <summary>
/// The result of a single receive-and-process cycle performed by a <see cref="TypedQueueListener{T}"/>.
/// </summary>
public enum QueueMessageOutcome
{
    /// <summary>
    /// No message was available on the queue.
    /// </summary>
    Empty,

    /// <summary>
    /// A message was received and the handler completed successfully; the message was deleted.
    /// </summary>
    Processed,

    /// <summary>
    /// A message was received but the handler threw; the message was released for retry.
    /// </summary>
    Failed,

    /// <summary>
    /// A message reached the dequeue threshold and was moved to the poison queue without being handled.
    /// </summary>
    Poisoned
}
