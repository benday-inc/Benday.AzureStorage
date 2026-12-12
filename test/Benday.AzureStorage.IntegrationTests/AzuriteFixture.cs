using System.Net.Http;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Storage.Blobs;
using Benday.AzureStorage.Blobs;
using Benday.AzureStorage.Configuration;
using Benday.AzureStorage.Utilities;
using Benday.Common.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Benday.AzureStorage.IntegrationTests;

/// <summary>
/// A token credential that mints the bearer token the Azurite emulator accepts when it is
/// started with "--oauth basic". Azurite decodes the token rather than verifying its
/// signature, but it does require a well-formed JWT carrying iat, nbf, exp, an issuer under
/// sts.windows.net, a storage audience, and the oid/tid that the delegation key is derived
/// from. This exists so the emulator-backed tests can run anywhere, including CI, without
/// anyone being signed in to Azure.
/// </summary>
public sealed class AzuriteTokenCredential : TokenCredential
{
    private const string ObjectId = "11111111-2222-3333-4444-555555555555";
    private const string TenantId = "66666666-7777-8888-9999-000000000000";

    public override AccessToken GetToken(
        TokenRequestContext requestContext, CancellationToken cancellationToken)
    {
        return CreateToken();
    }

    public override ValueTask<AccessToken> GetTokenAsync(
        TokenRequestContext requestContext, CancellationToken cancellationToken)
    {
        return new ValueTask<AccessToken>(CreateToken());
    }

    private static AccessToken CreateToken()
    {
        var now = DateTimeOffset.UtcNow;
        var expiresOn = now.AddHours(1);

        var header = new Dictionary<string, object>
        {
            ["alg"] = "RS256",
            ["typ"] = "JWT"
        };

        var payload = new Dictionary<string, object>
        {
            ["aud"] = "https://storage.azure.com",
            ["iss"] = $"https://sts.windows.net/{TenantId}/",
            ["iat"] = now.AddMinutes(-5).ToUnixTimeSeconds(),
            ["nbf"] = now.AddMinutes(-5).ToUnixTimeSeconds(),
            ["exp"] = expiresOn.ToUnixTimeSeconds(),
            ["oid"] = ObjectId,
            ["tid"] = TenantId
        };

        var token = $"{Encode(header)}.{Encode(payload)}.{Base64Url("emulator"u8.ToArray())}";

        return new AccessToken(token, expiresOn);
    }

    private static string Encode(Dictionary<string, object> value)
    {
        return Base64Url(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value)));
    }

    private static string Base64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}

/// <summary>
/// Shared connection to a locally running Azurite emulator. Tests that need it check
/// <see cref="IsAvailable"/> and skip when the emulator is not running, so the suite stays
/// green on a machine without Docker.
/// </summary>
public sealed class AzuriteFixture : IDisposable
{
    /// <summary>
    /// Azurite's well-known emulator account.
    /// </summary>
    public const string AccountName = "devstoreaccount1";

    /// <summary>
    /// Azurite must be started over HTTPS for OAuth to work at all, and its development
    /// certificate is self-signed, so the transport below accepts it deliberately.
    /// </summary>
    public const string BlobServiceUri = "https://127.0.0.1:10000/devstoreaccount1";

    private readonly HttpClient _httpClient;

    public AzuriteFixture()
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        Config = new AzureStorageConfig
        {
            UseDefaultAzureCredential = true,
            AccountName = AccountName,
            BlobServiceUri = BlobServiceUri,
            CreateStructures = true
        };

        var options = new BlobClientOptions
        {
            Transport = new HttpClientTransport(_httpClient)
        };

        ServiceClient = new BlobServiceClient(
            Config.GetBlobServiceUri(), new AzuriteTokenCredential(), options);

        IsAvailable = ProbeForOAuthAzurite();
        SkipReason =
            "Azurite is not reachable at " + BlobServiceUri + " with OAuth enabled. " +
            "Start it with: azurite --oauth basic --cert <pem> --key <pem>.";

        // In CI the emulator is supposed to be there, so an unreachable one is a real failure --
        // skipping would hide it behind a green run with no tests in it.
        if (!IsAvailable &&
            string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(SkipReason + " CI=true, so this is a failure rather than a skip.");
        }
    }

    public AzureStorageConfig Config { get; }

    public BlobServiceClient ServiceClient { get; }

    /// <summary>
    /// True when an Azurite emulator with OAuth enabled answered on the expected endpoint.
    /// </summary>
    public bool IsAvailable { get; }

    public string SkipReason { get; }

    /// <summary>
    /// Builds a repository for a container, creating the container if it does not exist.
    /// </summary>
    public IBlobRepository CreateRepository(string containerName)
    {
        return new BlobRepository(
            ServiceClient,
            Config,
            new MimeTypeUtil(),
            NullLogger<BlobRepository>.Instance,
            containerName);
    }

    /// <summary>
    /// Fetches a URI with the emulator's self-signed certificate accepted, which is how a
    /// browser holding a SAS link would reach the blob.
    /// </summary>
    public async Task<HttpResponseMessage> GetAsync(Uri uri)
    {
        return await _httpClient.GetAsync(uri);
    }

    private bool ProbeForOAuthAzurite()
    {
        try
        {
            // An unauthenticated list is expected to fail; what matters is that something
            // spoke HTTPS on the port at all.
            var response = _httpClient
                .GetAsync($"{BlobServiceUri}?comp=list")
                .GetAwaiter().GetResult();

            return response is not null;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}

/// <summary>
/// Minimal blob owner used to exercise <see cref="BlobBridge{T}"/> against the emulator.
/// </summary>
public sealed class TestRunStub : IBlobOwner
{
    public string TenantId { get; set; } = "tenant-1";

    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string GetBlobPrefix() => $"{TenantId}/testruns/{Id}/";
}
