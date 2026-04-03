using System.Text;
using System.Text.Json;
using Azure.Storage.Queues;
using Microsoft.Extensions.Logging;

namespace Benday.AzureStorage.Queues;

public class TypedQueueClient<T> where T : class
{
    private readonly QueueClient _queueClient;
    private readonly QueueClient _poisonQueueClient;
    private readonly TypedQueueOptions<T> _options;
    private readonly ILogger _logger;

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

    public string QueueName => _options.QueueName;

    public async Task<string> SendAsync(T message)
    {
        var json = JsonSerializer.Serialize(message);
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        var response = await _queueClient.SendMessageAsync(base64);
        _logger.LogDebug("Sent message {MessageId} to queue {QueueName}",
            response.Value.MessageId, QueueName);
        return response.Value.MessageId;
    }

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

    public async Task CompleteAsync(TypedQueueMessage<T> message)
    {
        await _queueClient.DeleteMessageAsync(message.MessageId, message.PopReceipt);
    }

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

    public async Task ReleaseAsync(
        TypedQueueMessage<T> message, TimeSpan? visibilityDelay = null)
    {
        await _queueClient.UpdateMessageAsync(
            message.MessageId,
            message.PopReceipt,
            visibilityTimeout: visibilityDelay ?? TimeSpan.FromSeconds(5));
    }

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

    public async Task<int> GetApproximateMessageCountAsync()
    {
        var properties = await _queueClient.GetPropertiesAsync();
        return properties.Value.ApproximateMessagesCount;
    }

    public async Task<int> GetApproximatePoisonMessageCountAsync()
    {
        var properties = await _poisonQueueClient.GetPropertiesAsync();
        return properties.Value.ApproximateMessagesCount;
    }
}
