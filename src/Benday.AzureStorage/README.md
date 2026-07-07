# Benday.AzureStorage

Simplified Azure Storage access for .NET -- blob repositories, Table Storage repositories, typed queue clients, queue health checks, and DI helpers.

Targets .NET 8.0, 9.0, and 10.0.

Written by Benjamin Day
Pluralsight Author | Microsoft MVP
[https://www.benday.com](https://www.benday.com)
[https://www.honestcheetah.com](https://www.honestcheetah.com)
info@benday.com
YouTube: [https://www.youtube.com/@_benday](https://www.youtube.com/@_benday)

## Installation

```bash
dotnet add package Benday.AzureStorage --version 1.0.0-alpha
```

## Configuration

Add an `AzureStorage` section to your `appsettings.json`:

```json
{
  "AzureStorage": {
    "ConnectionString": "your-connection-string",
    "CreateStructures": true
  }
}
```

For local development with Azurite:

```json
{
  "AzureStorage": {
    "UseDevelopmentStorage": true,
    "CreateStructures": true
  }
}
```

For Managed Identity (DefaultAzureCredential):

```json
{
  "AzureStorage": {
    "AccountName": "mystorageaccount",
    "UseDefaultAzureCredential": true,
    "CreateStructures": true
  }
}
```

Setting `CreateStructures` to `true` automatically creates containers, tables, and queues if they don't exist.

## Service Registration

Register core Azure Storage services in `Program.cs`:

```csharp
builder.Services.AddBendayAzureStorage(builder.Configuration);
```

This registers `AzureStorageConfig`, `BlobServiceClient`, `TableServiceClient`, `QueueClientFactory`, and `IMimeTypeUtil` as singletons.

Then register the specific resources you need:

```csharp
// Blob container
builder.Services.AddBlobRepository("my-container");

// Table Storage repository
builder.Services.AddTableRepository<CustomerRepository, CustomerEntity>();

// Typed queue
builder.Services.AddTypedQueue<OrderMessage>("order-queue", opts =>
{
    opts.MaxDequeueCount = 3;
});
```

## Table Storage

### Define an Entity

Table Storage entities must implement both `ITableEntity` (from `Azure.Data.Tables`) and `IEntityIdentity<string>` (from `Benday.Common.Interfaces`):

```csharp
using Azure;
using Azure.Data.Tables;
using Benday.Common.Interfaces;

public class CustomerEntity : ITableEntity, IEntityIdentity<string>
{
    public string Id { get; set; } = string.Empty;
    public string PartitionKey { get; set; } = "default";
    public string RowKey { get; set; } = string.Empty;
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }

    // Your custom properties
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
}
```

### Create a Repository

Extend `TableRepository<T>` and provide the table name:

```csharp
using Benday.AzureStorage.Tables;

public class CustomerRepository : TableRepository<CustomerEntity>
{
    public CustomerRepository(
        TableServiceClient serviceClient,
        AzureStorageConfig config,
        ILogger<CustomerRepository> logger)
        : base(serviceClient, config, logger)
    {
    }

    protected override string TableName => "customers";

    // Optional: override the default partition key
    protected override string DefaultPartitionKey => "default";
}
```

### Use the Repository

```csharp
public class CustomerService
{
    private readonly ITableRepository<CustomerEntity> _repo;

    public CustomerService(ITableRepository<CustomerEntity> repo)
    {
        _repo = repo;
    }

    public async Task CreateCustomerAsync(string name, string email, string region)
    {
        var customer = new CustomerEntity
        {
            Id = Guid.NewGuid().ToString(),
            RowKey = Guid.NewGuid().ToString(),
            PartitionKey = region,
            Name = name,
            Email = email,
            Region = region
        };

        await _repo.SaveAsync(customer);
    }

    public async Task<CustomerEntity?> GetCustomerAsync(string region, string id)
    {
        return await _repo.GetByIdAsync(partitionKey: region, rowKey: id);
    }

    public async Task<IList<CustomerEntity>> GetCustomersByRegionAsync(string region)
    {
        return await _repo.GetAllAsync(partitionKey: region);
    }

    public async Task<IList<CustomerEntity>> SearchByNameAsync(string namePrefix)
    {
        return await _repo.QueryAsync(c => c.Name.CompareTo(namePrefix) >= 0);
    }

    public async Task DeleteCustomerAsync(string region, string id)
    {
        await _repo.DeleteAsync(partitionKey: region, rowKey: id);
    }
}
```

The overloads that take only a `string id` (no partition key) use the `DefaultPartitionKey` value automatically.

## Blob Repository

```csharp
public class ReportService
{
    private readonly IBlobRepository _blobs;

    public ReportService(IBlobRepository blobs)
    {
        _blobs = blobs;
    }

    public async Task<string> UploadReportAsync(string path, Stream content)
    {
        return await _blobs.UploadAsync(path, content);
    }

    public async Task<byte[]> DownloadReportAsync(string path)
    {
        return await _blobs.DownloadBytesAsync(path);
    }

    public async Task<bool> ReportExistsAsync(string path)
    {
        return await _blobs.ExistsAsync(path);
    }

    public Uri GetReportUrl(string path)
    {
        return _blobs.GetSasUri(path, expiry: TimeSpan.FromHours(1));
    }
}
```

## Typed Queues

```csharp
public class OrderMessage
{
    public string OrderId { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public decimal Total { get; set; }
}
```

```csharp
public class OrderQueueService
{
    private readonly TypedQueueClient<OrderMessage> _queue;

    public OrderQueueService(TypedQueueClient<OrderMessage> queue)
    {
        _queue = queue;
    }

    public async Task EnqueueOrderAsync(string orderId, string customerId, decimal total)
    {
        await _queue.SendAsync(new OrderMessage
        {
            OrderId = orderId,
            CustomerId = customerId,
            Total = total
        });
    }

    public async Task ProcessNextAsync()
    {
        var message = await _queue.ReceiveAsync(visibilityTimeout: TimeSpan.FromMinutes(5));

        if (message == null)
            return; // Queue is empty

        // Check for poison messages first
        if (await _queue.MoveToPoisonIfNeededAsync(message))
            return; // Moved to poison queue

        try
        {
            Console.WriteLine($"Processing order {message.Body!.OrderId}");
            await _queue.CompleteAsync(message);
        }
        catch
        {
            // Release back to queue for retry
            await _queue.ReleaseAsync(message, visibilityDelay: TimeSpan.FromSeconds(30));
            throw;
        }
    }
}
```

Messages are JSON-serialized and Base64-encoded automatically. Messages that exceed `MaxDequeueCount` are moved to a poison queue (default name: `{queueName}-poison`).

## Queue Listeners

`TypedQueueListener<T>` continuously polls a queue and hands each message to an `IQueueMessageHandler<T>`. It builds on `TypedQueueClient<T>` and owns the reusable plumbing -- the polling loop with backoff, per-message elapsed-time logging, releasing failed messages for retry, and moving poison messages aside -- so your handler contains only the domain logic.

Implement a handler:

```csharp
using Benday.AzureStorage.Queues;

public class OrderMessageHandler : IQueueMessageHandler<OrderMessage>
{
    private readonly ILogger<OrderMessageHandler> _logger;

    public OrderMessageHandler(ILogger<OrderMessageHandler> logger)
    {
        _logger = logger;
    }

    public async Task HandleAsync(
        TypedQueueMessage<OrderMessage> message, CancellationToken cancellationToken)
    {
        var order = message.Body!;

        _logger.LogInformation("Processing order {OrderId}", order.OrderId);

        await FulfillOrderAsync(order, cancellationToken);

        // Return normally to complete (delete) the message.
        // Throw to release it for retry; once it reaches MaxDequeueCount the
        // listener moves it to the poison queue automatically.
    }
}
```

Register it as a hosted background service:

```csharp
builder.Services.AddQueueListener<OrderMessage, OrderMessageHandler>(
    "order-queue",
    configureListener: opts =>
    {
        opts.PollingIntervalWhenEmpty = TimeSpan.FromSeconds(10);
        opts.VisibilityTimeout = TimeSpan.FromMinutes(5);
        opts.HeartbeatInterval = TimeSpan.FromMinutes(1);
    },
    configureQueue: queue => queue.MaxDequeueCount = 5);
```

The generic host starts the listener on startup and stops it on shutdown. `AddQueueListener` also registers the underlying `TypedQueueClient<OrderMessage>` (unless you already registered it with `AddTypedQueue`). Because `TypedQueueListener<T>` is a `BackgroundService`, a console or CLI app can register it the same way -- no web host required.

### One-Shot / Triggered Hosts (e.g. Azure Container Apps Jobs)

For a host triggered per message rather than left running, register the listener *without* hosting it and drive a single pass yourself:

```csharp
builder.Services.AddQueueListener<OrderMessage, OrderMessageHandler>(
    "order-queue",
    hostAsBackgroundService: false);
```

```csharp
var listener = app.Services.GetRequiredService<TypedQueueListener<OrderMessage>>();

// Handle a single message, then exit -- keeps each job invocation isolated.
int processed = await listener.RunOnceAsync();
```

By default `RunOnceAsync` handles at most one message per call. Set `DrainUntilEmpty = true` in `configureListener` to keep processing until the queue is empty.

## Health Checks

Monitor queue depth with ASP.NET Core health checks:

```csharp
builder.Services.AddHealthChecks()
    .AddAzureQueueCheck("order-queue-health", opts =>
    {
        opts.QueueName = "order-queue";
        opts.DegradedThreshold = 50;    // Degraded when >= 50 messages
        opts.UnhealthyThreshold = 200;  // Unhealthy when >= 200 messages
        opts.PoisonIsUnhealthy = true;  // Any poison messages = unhealthy
    });
```

## License

MIT
