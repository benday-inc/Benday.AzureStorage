# CLAUDE.md

## Project Overview

One NuGet library for working with Azure Storage in .NET:

- **Benday.AzureStorage** (v1.6) — Blob repositories, Table Storage repositories,
  typed queue clients, queue health checks, DI helpers, MIME type utilities, and
  the `BlobBridge` for connecting `IBlobOwner` entities to blob attachments
  (storage-backend-agnostic).

Targets .NET 10.0 and 11.0.
Depends on `Benday.Common.Interfaces` NuGet package for shared identity and repository interfaces.

> The former **Benday.BlobStorage** package was merged into Benday.AzureStorage.
> `BlobBridge<T>` now lives in the `Benday.AzureStorage.Blobs` namespace.

## Build Commands

```bash
# Build everything
dotnet build Benday.AzureStorage.slnx

# Build the project
dotnet build src/Benday.AzureStorage/Benday.AzureStorage.csproj

# Run tests
dotnet test test/Benday.AzureStorage.UnitTests/Benday.AzureStorage.UnitTests.csproj

# Generate the NuGet package
dotnet pack src/Benday.AzureStorage/Benday.AzureStorage.csproj
```

## Architecture

Benday.AzureStorage has five areas:
- **Blobs** — `BlobRepository` implementing `IBlobRepository`. One instance per container.
  Also `BlobBridge<T>`, which connects entities implementing `IBlobOwner` to blob
  attachments, composing blob paths from `IBlobOwner.GetBlobPrefix()` + filename.
- **Tables** — Abstract `TableRepository<T>` implementing shared `IAsyncReadableRepository<T, string>`.
  Concrete repos override `TableName`.
- **Queues** — `QueueClientFactory` for client lifecycle, `TypedQueueClient<T>` for
  typed send/receive with JSON serialization and poison message handling, and
  `TypedQueueListener<T>` (a `BackgroundService`) which drives an `IQueueMessageHandler<T>`
  per message with a polling loop, per-message elapsed-time logging, release-on-failure
  retry, and poison handling. `RunOnceAsync` supports single-message or drain-until-empty
  passes for triggered/one-shot hosts (e.g. Azure Container Apps jobs). Register with
  `AddQueueListener<T, THandler>`.
- **HealthChecks** — `AzureQueueHealthCheck` implementing ASP.NET Core `IHealthCheck`.
- **Utilities** — `MimeTypeUtil` for content type resolution.

## Key Dependencies

- `Benday.Common.Interfaces` — `IEntityIdentity<TKey>`, `IOwnedItem<TKey>`, `IBlobOwner`,
  `IAsyncReadableRepository<T, TKey>`, `IAsyncOwnedItemRepository<T, TKey>`
- `Azure.Storage.Blobs`, `Azure.Storage.Queues`, `Azure.Data.Tables` (v12.x)
- `Azure.Identity` for `DefaultAzureCredential` support

## Testing

Unit tests need no Azure connection or emulator. The integration tests
(`test/Benday.AzureStorage.IntegrationTests`) run against Azurite started with OAuth + HTTPS
(`./start-azurite.ps1` with `devcert/azurite-cert.pem` and `devcert/azurite-key.pem` present);
they skip when it isn't running, except in CI (`CI=true`), where an unreachable emulator fails
the run. The `integration-tests` job in `.github/workflows/benday-azurestorage.yml` generates
the certificate and starts Azurite in Docker on every push and pull request.
Tests use xUnit and Moq. Test projects target net10.0 and net11.0.
