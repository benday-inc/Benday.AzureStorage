using System.Text;
using System.Text.Json;
using Azure.Storage.Queues;
using Microsoft.Extensions.Logging;

namespace Benday.AzureStorage.Queues;

/// <summary>
/// A strongly typed wrapper over an Azure Storage <see cref="QueueClient"/> that serializes
/// messages of type <typeparamref name="T"/> to Base64-encoded JSON and provides send, receive,
/// complete, release, peek, and poison-message handling operations.
/// </summary>
/// <typeparam name="T">The reference type of the messages sent to and received from the queue.</typeparam>
public class TypedQueueClient<T> where T : class
{
    private readonly QueueClient _queueClient;
    private readonly QueueClient _poisonQueueClient;
    private readonly TypedQueueOptions<T> _options;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TypedQueueClient{T}"/> class, obtaining the
    /// primary and poison queue clients from the supplied factory using the configured queue name.
    /// </summary>
    /// <param name="factory">Factory used to obtain the underlying primary and poison queue clients.</param>
    /// <param name="options">Configuration controlling queue name, dequeue thresholds, and poison handling.</param>
    /// <param name="logger">Logger used to record send and poison-message events.</param>
    public TypedQueueClient(
        QueueClientFactory factory,
        TypedQueueOptions<T> options,
        ILogger logger)
    {
        _options = options;
        _logger = logger;
        _queueClient = factory.GetClient(options.QueueName);
        _poisonQueueClient = factory.GetClient(options.QueueName, poisonQueue: true);
    }

    /// <summary>
    /// Gets the name of the queue this client sends to and receives from.
    /// </summary>
    public string QueueName => _options.QueueName;

    /// <summary>
    /// Serializes the message to JSON, Base64-encodes it, and sends it to the queue.
    /// </summary>
    /// <param name="message">The message to send.</param>
    /// <returns>A task that resolves to the identifier assigned to the enqueued message.</returns>
    public async Task<string> SendAsync(T message)
    {
        var json = JsonSerializer.Serialize(message);
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        var response = await _queueClient.SendMessageAsync(base64);
        _logger.LogDebug("Sent message {MessageId} to queue {QueueName}",
            response.Value.MessageId, QueueName);
        return response.Value.MessageId;
    }

    /// <summary>
    /// Receives a single message from the queue, decoding and deserializing its body to <typeparamref name="T"/>.
    /// The message becomes invisible to other consumers for the visibility timeout.
    /// </summary>
    /// <param name="visibilityTimeout">
    /// How long the received message stays invisible to other consumers. Defaults to 90 seconds when null.
    /// </param>
    /// <returns>
    /// A task that resolves to the received <see cref="TypedQueueMessage{T}"/>, or null if the queue is empty.
    /// </returns>
    public async Task<TypedQueueMessage<T>?> ReceiveAsync(
        TimeSpan? visibilityTimeout = null)
    {
        var response = await _queueClient.ReceiveMessageAsync(
            visibilityTimeout ?? TimeSpan.FromSeconds(90));

        if (response.Value == null)
        {
            return null;
        }

        var raw = response.Value;
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(raw.MessageText));

        return new TypedQueueMessage<T>
        {
            MessageId = raw.MessageId,
            PopReceipt = raw.PopReceipt,
            DequeueCount = raw.DequeueCount,
            InsertedOn = raw.InsertedOn,
            Body = JsonSerializer.Deserialize<T>(json),
            RawMessageText = raw.MessageText
        };
    }

    /// <summary>
    /// Completes processing of a message by deleting it from the queue using its pop receipt.
    /// </summary>
    /// <param name="message">The received message to delete.</param>
    /// <returns>A task that completes when the message has been deleted.</returns>
    public async Task CompleteAsync(TypedQueueMessage<T> message)
    {
        await _queueClient.DeleteMessageAsync(message.MessageId, message.PopReceipt);
    }

    /// <summary>
    /// Moves the message to the poison queue and deletes it from the primary queue when its dequeue
    /// count has reached the configured (or supplied) threshold. Invokes the configured
    /// <see cref="TypedQueueOptions{T}.OnPoisonMessage"/> callback when a message is poisoned.
    /// </summary>
    /// <param name="message">The received message to evaluate.</param>
    /// <param name="maxDequeueCount">
    /// Optional dequeue threshold override; when null, the value from the options is used.
    /// </param>
    /// <returns>
    /// A task that resolves to true if the message was moved to the poison queue; otherwise false.
    /// </returns>
    public async Task<bool> MoveToPoisonIfNeededAsync(
        TypedQueueMessage<T> message, int? maxDequeueCount = null)
    {
        var threshold = maxDequeueCount ?? _options.MaxDequeueCount;

        if (message.DequeueCount < threshold)
        {
            return false;
        }

        await _poisonQueueClient.SendMessageAsync(message.RawMessageText);
        await _queueClient.DeleteMessageAsync(message.MessageId, message.PopReceipt);

        _logger.LogWarning(
            "Moved message {MessageId} to poison queue after {DequeueCount} attempts",
            message.MessageId, message.DequeueCount);

        if (_options.OnPoisonMessage != null)
        {
            await _options.OnPoisonMessage(message);
        }

        return true;
    }

    /// <summary>
    /// Releases the message back to the queue so it becomes visible again after a delay,
    /// making it available for redelivery.
    /// </summary>
    /// <param name="message">The received message to release.</param>
    /// <param name="visibilityDelay">
    /// How long before the message becomes visible again. Defaults to 5 seconds when null.
    /// </param>
    /// <returns>A task that completes when the message visibility has been updated.</returns>
    public async Task ReleaseAsync(
        TypedQueueMessage<T> message, TimeSpan? visibilityDelay = null)
    {
        await _queueClient.UpdateMessageAsync(
            message.MessageId,
            message.PopReceipt,
            visibilityTimeout: visibilityDelay ?? TimeSpan.FromSeconds(5));
    }

    /// <summary>
    /// Peeks at messages in the queue without dequeuing them, deserializing each body to <typeparamref name="T"/>.
    /// Peeked messages have no pop receipt and cannot be completed or released.
    /// </summary>
    /// <param name="maxMessages">The maximum number of messages to peek. Defaults to 10.</param>
    /// <returns>A task that resolves to a read-only list of peeked messages.</returns>
    public async Task<IReadOnlyList<TypedQueueMessage<T>>> PeekAsync(
        int maxMessages = 10)
    {
        var response = await _queueClient.PeekMessagesAsync(maxMessages);
        var results = new List<TypedQueueMessage<T>>();

        foreach (var msg in response.Value)
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(msg.MessageText));
            results.Add(new TypedQueueMessage<T>
            {
                MessageId = msg.MessageId,
                DequeueCount = msg.DequeueCount,
                InsertedOn = msg.InsertedOn,
                Body = JsonSerializer.Deserialize<T>(json),
                RawMessageText = msg.MessageText
            });
        }

        return results;
    }

    /// <summary>
    /// Gets the approximate number of messages currently in the primary queue.
    /// </summary>
    /// <returns>A task that resolves to the approximate message count.</returns>
    public async Task<int> GetApproximateMessageCountAsync()
    {
        var properties = await _queueClient.GetPropertiesAsync();
        return properties.Value.ApproximateMessagesCount;
    }

    /// <summary>
    /// Gets the approximate number of messages currently in the poison queue.
    /// </summary>
    /// <returns>A task that resolves to the approximate poison message count.</returns>
    public async Task<int> GetApproximatePoisonMessageCountAsync()
    {
        var properties = await _poisonQueueClient.GetPropertiesAsync();
        return properties.Value.ApproximateMessagesCount;
    }
}
