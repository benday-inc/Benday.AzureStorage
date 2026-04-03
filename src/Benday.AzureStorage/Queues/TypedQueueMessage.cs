namespace Benday.AzureStorage.Queues;

public class TypedQueueMessage<T> where T : class
{
    public string MessageId { get; set; } = string.Empty;
    public string PopReceipt { get; set; } = string.Empty;
    public long DequeueCount { get; set; }
    public DateTimeOffset? InsertedOn { get; set; }
    public T? Body { get; set; }
    public string RawMessageText { get; set; } = string.Empty;
}
