using Azure;
using Azure.Storage.Queues;
using Azure.Storage.Queues.Models;
using Benday.AzureStorage.Configuration;
using Benday.AzureStorage.HealthChecks;
using Benday.AzureStorage.Queues;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;
using Xunit;

namespace Benday.AzureStorage.UnitTests;

public class AzureQueueHealthCheckTests
{
    private readonly Mock<QueueClientFactory> _mockFactory;
    private readonly Mock<QueueClient> _mockQueueClient;
    private readonly Mock<QueueClient> _mockPoisonClient;

    public AzureQueueHealthCheckTests()
    {
        _mockQueueClient = new Mock<QueueClient>();
        _mockPoisonClient = new Mock<QueueClient>();
        _mockFactory = new Mock<QueueClientFactory>(new AzureStorageConfig());

        _mockFactory
            .Setup(f => f.GetClient("test-queue", false))
            .Returns(_mockQueueClient.Object);
        _mockFactory
            .Setup(f => f.GetClient("test-queue", true))
            .Returns(_mockPoisonClient.Object);
    }

    private AzureQueueHealthCheck CreateSut(AzureQueueHealthCheckOptions options)
    {
        return new AzureQueueHealthCheck(_mockFactory.Object, options);
    }

    private void SetupQueueDepths(int queueDepth, int poisonDepth)
    {
        var queueProperties = QueuesModelFactory.QueueProperties(
            metadata: new Dictionary<string, string>(),
            approximateMessagesCount: queueDepth);

        var poisonProperties = QueuesModelFactory.QueueProperties(
            metadata: new Dictionary<string, string>(),
            approximateMessagesCount: poisonDepth);

        _mockQueueClient
            .Setup(c => c.GetPropertiesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(queueProperties, Mock.Of<Response>()));

        _mockPoisonClient
            .Setup(c => c.GetPropertiesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(poisonProperties, Mock.Of<Response>()));
    }

    [Fact]
    public async Task CheckHealth_UnderThresholds_ReturnsHealthy()
    {
        SetupQueueDepths(10, 0);
        var options = new AzureQueueHealthCheckOptions
        {
            QueueName = "test-queue",
            DegradedThreshold = 50,
            UnhealthyThreshold = 200
        };

        var sut = CreateSut(options);
        var result = await sut.CheckHealthAsync(
            new HealthCheckContext(), 
            TestContext.Current.CancellationToken);

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal(10, result.Data["queueDepth"]);
    }

    [Fact]
    public async Task CheckHealth_AboveDegradedThreshold_ReturnsDegraded()
    {
        SetupQueueDepths(75, 0);
        var options = new AzureQueueHealthCheckOptions
        {
            QueueName = "test-queue",
            DegradedThreshold = 50,
            UnhealthyThreshold = 200
        };

        var sut = CreateSut(options);
        var result = await sut.CheckHealthAsync(
            new HealthCheckContext(), 
            TestContext.Current.CancellationToken);

        Assert.Equal(HealthStatus.Degraded, result.Status);
    }

    [Fact]
    public async Task CheckHealth_AboveUnhealthyThreshold_ReturnsUnhealthy()
    {
        SetupQueueDepths(250, 0);
        var options = new AzureQueueHealthCheckOptions
        {
            QueueName = "test-queue",
            DegradedThreshold = 50,
            UnhealthyThreshold = 200
        };

        var sut = CreateSut(options);
        var result = await sut.CheckHealthAsync(
            new HealthCheckContext(), 
            TestContext.Current.CancellationToken);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task CheckHealth_PoisonMessages_WhenPoisonIsUnhealthy_ReturnsUnhealthy()
    {
        SetupQueueDepths(5, 3);
        var options = new AzureQueueHealthCheckOptions
        {
            QueueName = "test-queue",
            PoisonIsUnhealthy = true
        };

        var sut = CreateSut(options);
        var result = await sut.CheckHealthAsync(
            new HealthCheckContext(), 
            TestContext.Current.CancellationToken);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Equal(3, result.Data["poisonDepth"]);
    }

    [Fact]
    public async Task CheckHealth_PoisonMessages_WhenPoisonIsNotUnhealthy_ReturnsHealthy()
    {
        SetupQueueDepths(5, 3);
        var options = new AzureQueueHealthCheckOptions
        {
            QueueName = "test-queue",
            PoisonIsUnhealthy = false,
            DegradedThreshold = 50,
            UnhealthyThreshold = 200
        };

        var sut = CreateSut(options);
        var result = await sut.CheckHealthAsync(
            new HealthCheckContext(), 
            TestContext.Current.CancellationToken);

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task CheckHealth_AlwaysIncludesDataKeys()
    {
        SetupQueueDepths(0, 0);
        var options = new AzureQueueHealthCheckOptions { QueueName = "test-queue" };

        var sut = CreateSut(options);
        var result = await sut.CheckHealthAsync(
            new HealthCheckContext(), 
            TestContext.Current.CancellationToken);

        Assert.Contains("queueDepth", result.Data.Keys);
        Assert.Contains("poisonDepth", result.Data.Keys);
        Assert.Contains("queueName", result.Data.Keys);
        Assert.Equal("test-queue", result.Data["queueName"]);
    }
}
