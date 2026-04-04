# Benday.AzureStorage

Two NuGet libraries for working with Azure Storage in .NET.

| Package | Description |
|---------|-------------|
| **Benday.AzureStorage** | Blob repositories, Table Storage repositories, typed queue clients, health checks, and DI helpers |
| **Benday.BlobStorage** | Connects entities implementing `IBlobOwner` to blob attachments -- works with any storage backend (Cosmos DB, Table Storage, EF Core, etc.) |

Both target .NET 8.0, 9.0, and 10.0.

Written by Benjamin Day  
Pluralsight Author | Microsoft MVP  
https://www.benday.com  
https://www.honestcheetah.com  
info@benday.com  
YouTube: https://www.youtube.com/@_benday  

## Installation

```bash
dotnet add package Benday.AzureStorage --version 1.0.0-alpha
dotnet add package Benday.BlobStorage --version 1.0.0-alpha
```

## Configuration

Add an `AzureStorage` section to your `appsettings.json`:

```json
{
  "AzureStorage": {
    "ConnectionString": "DefaultEndpointsProtocol=https;AccountName=...;AccountKey=...;EndpointSuffix=core.windows.net",
    "CreateStructures": true
  }
}
```

For local development with the Azure Storage Emulator / Azurite:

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

Register the core Azure Storage services in `Program.cs`:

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

---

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

### Register and Use It

```csharp
// In Program.cs
builder.Services.AddTableRepository<CustomerRepository, CustomerEntity>();
```

```csharp
// In your service or controller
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

---

## Blob Storage with IBlobOwner

The `BlobBridge<T>` class from **Benday.BlobStorage** lets you attach blobs to any entity that implements `IBlobOwner`. The entity's storage backend doesn't matter -- it could live in Cosmos DB, Table Storage, SQL Server, or anything else. The bridge just needs an `IBlobRepository` for the actual blob operations.

### Implement IBlobOwner on Your Entity

`IBlobOwner` requires a single method, `GetBlobPrefix()`, which returns the path prefix for all blobs belonging to that entity:

```csharp
using Benday.Common.Interfaces;

// This entity could be stored anywhere -- Cosmos DB, EF Core, Table Storage, etc.
public class Invoice : IBlobOwner
{
    public string TenantId { get; set; } = string.Empty;
    public string InvoiceId { get; set; } = string.Empty;

    // The blob prefix determines where this entity's files are stored in the container.
    // For example: "tenant-42/invoices/inv-123/"
    public string GetBlobPrefix() => $"{TenantId}/invoices/{InvoiceId}/";
}
```

### Use BlobBridge to Attach and Retrieve Files

```csharp
using Benday.BlobStorage;

public class InvoiceAttachmentService
{
    private readonly BlobBridge<Invoice> _bridge;

    public InvoiceAttachmentService(IBlobRepository blobRepository)
    {
        _bridge = new BlobBridge<Invoice>(blobRepository);
    }

    // Upload a file attachment
    public async Task<string> AttachFileAsync(Invoice invoice, string filename, Stream content)
    {
        // Stores the blob at "{GetBlobPrefix()}{filename}"
        // e.g., "tenant-42/invoices/inv-123/receipt.pdf"
        return await _bridge.AttachAsync(invoice, filename, content,
            metadata: new Dictionary<string, string>
            {
                ["uploaded-by"] = "system"
            });
    }

    // Upload from a local file path
    public async Task<string> AttachLocalFileAsync(Invoice invoice, string localPath)
    {
        var filename = Path.GetFileName(localPath);
        return await _bridge.AttachFileAsync(invoice, filename, localPath);
    }

    // Upload from a byte array
    public async Task<string> AttachBytesAsync(Invoice invoice, string filename, byte[] data)
    {
        return await _bridge.AttachBytesAsync(invoice, filename, data);
    }

    // List all attachments for an entity
    public async IAsyncEnumerable<string> ListAttachmentNamesAsync(Invoice invoice)
    {
        await foreach (var blob in _bridge.ListAttachmentsAsync(invoice))
        {
            yield return blob.Name;
        }
    }

    // Download an attachment
    public async Task<byte[]> DownloadAttachmentAsync(Invoice invoice, string filename)
    {
        return await _bridge.DownloadAttachmentBytesAsync(invoice, filename);
    }

    // Get a time-limited download URL
    public Uri GetDownloadUrl(Invoice invoice, string filename)
    {
        return _bridge.GetAttachmentSasUri(
            invoice,
            filename,
            expiry: TimeSpan.FromMinutes(15),
            downloadFilename: filename); // Sets Content-Disposition for browser downloads
    }

    // Check if an attachment exists
    public async Task<bool> HasAttachmentAsync(Invoice invoice, string filename)
    {
        return await _bridge.AttachmentExistsAsync(invoice, filename);
    }

    // Delete a specific attachment
    public async Task DeleteAttachmentAsync(Invoice invoice, string filename)
    {
        await _bridge.DeleteAttachmentAsync(invoice, filename);
    }

    // Delete all attachments for an entity
    public async Task DeleteAllAttachmentsAsync(Invoice invoice)
    {
        await _bridge.DeleteAttachmentsAsync(invoice, maxConcurrency: 25);
    }
}
```

### Combining IBlobOwner with Table Storage

An entity can implement both `IBlobOwner` and `ITableEntity` to store its data in Table Storage while keeping its file attachments in Blob Storage:

```csharp
using Azure;
using Azure.Data.Tables;
using Benday.Common.Interfaces;

public class ProjectDocument : ITableEntity, IEntityIdentity<string>, IBlobOwner
{
    public string Id { get; set; } = string.Empty;
    public string PartitionKey { get; set; } = "default";
    public string RowKey { get; set; } = string.Empty;
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }

    public string ProjectId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public string GetBlobPrefix() => $"projects/{ProjectId}/docs/{RowKey}/";
}
```

```csharp
public class ProjectDocumentRepository : TableRepository<ProjectDocument>
{
    public ProjectDocumentRepository(
        TableServiceClient serviceClient,
        AzureStorageConfig config,
        ILogger<ProjectDocumentRepository> logger)
        : base(serviceClient, config, logger) { }

    protected override string TableName => "projectdocuments";
}
```

```csharp
public class ProjectDocumentService
{
    private readonly ITableRepository<ProjectDocument> _tableRepo;
    private readonly BlobBridge<ProjectDocument> _blobBridge;

    public ProjectDocumentService(
        ITableRepository<ProjectDocument> tableRepo,
        IBlobRepository blobRepo)
    {
        _tableRepo = tableRepo;
        _blobBridge = new BlobBridge<ProjectDocument>(blobRepo);
    }

    public async Task<ProjectDocument> CreateDocumentAsync(
        string projectId, string title, string filename, Stream fileContent)
    {
        var doc = new ProjectDocument
        {
            Id = Guid.NewGuid().ToString(),
            RowKey = Guid.NewGuid().ToString(),
            PartitionKey = projectId,
            ProjectId = projectId,
            Title = title
        };

        // Save metadata to Table Storage
        await _tableRepo.SaveAsync(doc);

        // Attach the file to Blob Storage
        await _blobBridge.AttachAsync(doc, filename, fileContent);

        return doc;
    }

    public async Task DeleteDocumentAsync(string projectId, string documentId)
    {
        var doc = await _tableRepo.GetByIdAsync(projectId, documentId);

        if (doc != null)
        {
            // Delete blobs first, then the table row
            await _blobBridge.DeleteAttachmentsAsync(doc);
            await _tableRepo.DeleteAsync(projectId, documentId);
        }
    }
}
```

---

## Typed Queues

### Send and Receive Messages

```csharp
public class OrderMessage
{
    public string OrderId { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public decimal Total { get; set; }
}
```

Register the queue:

```csharp
builder.Services.AddTypedQueue<OrderMessage>("order-queue", opts =>
{
    opts.MaxDequeueCount = 5;
    opts.CreateIfNotExists = true;
});
```

Send and process messages:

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
            return; // Message exceeded max dequeue count, moved to poison queue

        try
        {
            // Process the message
            Console.WriteLine($"Processing order {message.Body!.OrderId}");

            // Mark as complete (deletes from queue)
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

---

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

---

## Blob Repository (Direct Usage)

If you don't need the `BlobBridge` pattern and want to work with blobs directly:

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

## License

MIT
