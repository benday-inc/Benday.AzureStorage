namespace Benday.AzureStorage.Queues;

public class TypedQueueOptions
{
    public string QueueName { get; set; } = string.Empty;
    public string PoisonQueueSuffix { get; set; } = "-poison";
    public int MaxDequeueCount { get; set; } = 5;
    public bool CreateIfNotExists { get; set; } = true;
}

public class TypedQueueOptions<T> : TypedQueueOptions where T : class
{
    public Func<TypedQueueMessage<T>, Task>? OnPoisonMessage { get; set; }

    public TypedQueueOptions() { }

    public TypedQueueOptions(TypedQueueOptions source)
    {
        QueueName = source.QueueName;
        PoisonQueueSuffix = source.PoisonQueueSuffix;
        MaxDequeueCount = source.MaxDequeueCount;
        CreateIfNotExists = source.CreateIfNotExists;
    }
}
