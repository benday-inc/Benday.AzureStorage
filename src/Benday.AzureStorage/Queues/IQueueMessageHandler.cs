namespace Benday.AzureStorage.Queues;

/// <summary>
/// Handles a single message received from a queue by a <see cref="TypedQueueListener{T}"/>.
/// Implementations contain only the domain processing logic; the listener owns receiving,
/// timing, completion, release-on-failure, and poison-message handling.
/// </summary>
/// <typeparam name="T">The reference type of the deserialized message body.</typeparam>
public interface IQueueMessageHandler<T> where T : class
{
    /// <summary>
    /// Processes a received message. Return normally to signal success (the listener deletes the
    /// message); throw to signal failure (the listener releases the message so it is retried and,
    /// once the dequeue threshold is reached, moved to the poison queue).
    /// </summary>
    /// <param name="message">The received message, with its body already deserialized to <typeparamref name="T"/>.</param>
    /// <param name="cancellationToken">A token that is signaled when the listener is stopping.</param>
    /// <returns>A task that completes when the message has been processed.</returns>
    Task HandleAsync(TypedQueueMessage<T> message, CancellationToken cancellationToken);
}
