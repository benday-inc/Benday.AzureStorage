# CLAUDE.md

## Project Overview

Two NuGet libraries for working with Azure Storage in .NET:

- **Benday.AzureStorage** (v1.0.0-alpha) — Blob repositories, Table Storage repositories,
  typed queue clients, queue health checks, DI helpers, MIME type utilities.
- **Benday.BlobStorage** (v1.0.0-alpha) — Bridge that connects any entity implementing
  `IBlobOwner` to blob attachments. Storage-backend-agnostic.

Both target .NET 8.0, 9.0, and 10.0.
Depends on `Benday.Common.Interfaces` NuGet package for shared identity and repository interfaces.

## Build Commands

```bash
# Build everything
dotnet build Benday.AzureStorage.sln

# Build individual projects
dotnet build src/Benday.AzureStorage/Benday.AzureStorage.csproj
dotnet build src/Benday.BlobStorage/Benday.BlobStorage.csproj

# Run tests
dotnet test test/Benday.AzureStorage.UnitTests/Benday.AzureStorage.UnitTests.csproj
dotnet test test/Benday.BlobStorage.UnitTests/Benday.BlobStorage.UnitTests.csproj

# Generate NuGet packages
dotnet pack src/Benday.AzureStorage/Benday.AzureStorage.csproj
dotnet pack src/Benday.BlobStorage/Benday.BlobStorage.csproj
```

## Architecture

Benday.AzureStorage has five areas:
- **Blobs** — `BlobRepository` implementing `IBlobRepository`. One instance per container.
- **Tables** — Abstract `TableRepository<T>` implementing shared `IAsyncReadableRepository<T, string>`.
  Concrete repos override `TableName`.
- **Queues** — `QueueClientFactory` for client lifecycle, `TypedQueueClient<T>` for
  typed send/receive with JSON serialization and poison message handling.
- **HealthChecks** — `AzureQueueHealthCheck` implementing ASP.NET Core `IHealthCheck`.
- **Utilities** — `MimeTypeUtil` for content type resolution.

Benday.BlobStorage has one class:
- **BlobBridge<T>** — connects entities implementing `IBlobOwner` to blob attachments.
  Composes blob paths from `IBlobOwner.GetBlobPrefix()` + filename.

## Key Dependencies

- `Benday.Common.Interfaces` — `IEntityIdentity<TKey>`, `IOwnedItem<TKey>`, `IBlobOwner`,
  `IAsyncReadableRepository<T, TKey>`, `IAsyncOwnedItemRepository<T, TKey>`
- `Azure.Storage.Blobs`, `Azure.Storage.Queues`, `Azure.Data.Tables` (v12.x)
- `Azure.Identity` for `DefaultAzureCredential` support

## Testing

Unit tests only. No Azure connection or emulator required.
Tests use xUnit and Moq. Test projects target net10.0.
