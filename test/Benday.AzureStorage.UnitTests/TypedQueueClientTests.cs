using System.Text;
using System.Text.Json;
using Azure;
using Azure.Storage.Queues;
using Azure.Storage.Queues.Models;
using Benday.AzureStorage.Queues;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Benday.AzureStorage.UnitTests;

public class TypedQueueClientTests
{
    private readonly Mock<QueueClientFactory> _mockFactory;
    private readonly Mock<QueueClient> _mockQueueClient;
    private readonly Mock<QueueClient> _mockPoisonQueueClient;
    private readonly TypedQueueOptions<TestMessage> _options;
    private readonly TypedQueueClient<TestMessage> _sut;

    public TypedQueueClientTests()
    {
        _mockQueueClient = new Mock<QueueClient>();
        _mockPoisonQueueClient = new Mock<QueueClient>();

        _mockFactory = new Mock<QueueClientFactory>(
            new Configuration.AzureStorageConfig());

        _mockFactory
            .Setup(f => f.GetClient("test-queue", false))
            .Returns(_mockQueueClient.Object);
        _mockFactory
            .Setup(f => f.GetClient("test-queue", true))
            .Returns(_mockPoisonQueueClient.Object);

        _options = new TypedQueueOptions<TestMessage>
        {
            QueueName = "test-queue",
            MaxDequeueCount = 5
        };

        _sut = new TypedQueueClient<TestMessage>(
            _mockFactory.Object,
            _options,
            Mock.Of<ILogger>());
    }

    [Fact]
    public async Task SendAsync_SerializesAndBase64Encodes()
    {
        var message = new TestMessage { Name = "test", Value = 42 };
        var expectedJson = JsonSerializer.Serialize(message);
        var expectedBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(expectedJson));

        var sendReceipt = QueuesModelFactory.SendReceipt(
            "msg-1", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(7),
            "pop-receipt", DateTimeOffset.UtcNow);

        _mockQueueClient
            .Setup(c => c.SendMessageAsync(expectedBase64))
            .ReturnsAsync(Response.FromValue(sendReceipt, Mock.Of<Response>()));

        var result = await _sut.SendAsync(message);

        Assert.Equal("msg-1", result);
        _mockQueueClient.Verify(
            c => c.SendMessageAsync(expectedBase64), Times.Once);
    }

    [Fact]
    public async Task ReceiveAsync_DecodesAndDeserializes()
    {
        var original = new TestMessage { Name = "received", Value = 99 };
        var json = JsonSerializer.Serialize(original);
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

        var queueMessage = QueuesModelFactory.QueueMessage(
            "msg-2", "pop-receipt-2", base64, 1,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddSeconds(90));

        _mockQueueClient
            .Setup(c => c.ReceiveMessageAsync(It.IsAny<TimeSpan?>(), default))
            .ReturnsAsync(Response.FromValue(queueMessage, Mock.Of<Response>()));

        var result = await _sut.ReceiveAsync();

        Assert.NotNull(result);
        Assert.Equal("msg-2", result.MessageId);
        Assert.Equal("pop-receipt-2", result.PopReceipt);
        Assert.Equal(1, result.DequeueCount);
        Assert.NotNull(result.Body);
        Assert.Equal("received", result.Body.Name);
        Assert.Equal(99, result.Body.Value);
    }

    [Fact]
    public async Task ReceiveAsync_EmptyQueue_ReturnsNull()
    {
        _mockQueueClient
            .Setup(c => c.ReceiveMessageAsync(It.IsAny<TimeSpan?>(), default))
            .ReturnsAsync(Response.FromValue<QueueMessage>(null!, Mock.Of<Response>()));

        var result = await _sut.ReceiveAsync();
        Assert.Null(result);
    }

    [Fact]
    public async Task MoveToPoisonIfNeeded_BelowThreshold_ReturnsFalse()
    {
        var message = new TypedQueueMessage<TestMessage>
        {
            MessageId = "msg-3",
            PopReceipt = "pop-3",
            DequeueCount = 2,
            RawMessageText = "raw"
        };

        var result = await _sut.MoveToPoisonIfNeededAsync(message);
        Assert.False(result);

        _mockPoisonQueueClient.Verify(
            c => c.SendMessageAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task MoveToPoisonIfNeeded_AboveThreshold_ReturnsTrueAndMoves()
    {
        var message = new TypedQueueMessage<TestMessage>
        {
            MessageId = "msg-4",
            PopReceipt = "pop-4",
            DequeueCount = 5,
            RawMessageText = "raw-message"
        };

        var sendReceipt = QueuesModelFactory.SendReceipt(
            "poison-msg-1", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(7),
            "pop-poison", DateTimeOffset.UtcNow);

        _mockPoisonQueueClient
            .Setup(c => c.SendMessageAsync("raw-message"))
            .ReturnsAsync(Response.FromValue(sendReceipt, Mock.Of<Response>()));

        _mockQueueClient
            .Setup(c => c.DeleteMessageAsync("msg-4", "pop-4", default))
            .ReturnsAsync(Mock.Of<Response>());

        var result = await _sut.MoveToPoisonIfNeededAsync(message);
        Assert.True(result);

        _mockPoisonQueueClient.Verify(
            c => c.SendMessageAsync("raw-message"), Times.Once);
        _mockQueueClient.Verify(
            c => c.DeleteMessageAsync("msg-4", "pop-4", default), Times.Once);
    }

    [Fact]
    public async Task MoveToPoisonIfNeeded_InvokesOnPoisonCallback()
    {
        TypedQueueMessage<TestMessage>? callbackMessage = null;

        _options.OnPoisonMessage = msg =>
        {
            callbackMessage = msg;
            return Task.CompletedTask;
        };

        var message = new TypedQueueMessage<TestMessage>
        {
            MessageId = "msg-5",
            PopReceipt = "pop-5",
            DequeueCount = 10,
            RawMessageText = "raw"
        };

        var sendReceipt = QueuesModelFactory.SendReceipt(
            "poison-msg-2", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(7),
            "pop-poison", DateTimeOffset.UtcNow);

        _mockPoisonQueueClient
            .Setup(c => c.SendMessageAsync("raw"))
            .ReturnsAsync(Response.FromValue(sendReceipt, Mock.Of<Response>()));

        _mockQueueClient
            .Setup(c => c.DeleteMessageAsync("msg-5", "pop-5", default))
            .ReturnsAsync(Mock.Of<Response>());

        await _sut.MoveToPoisonIfNeededAsync(message);

        Assert.NotNull(callbackMessage);
        Assert.Equal("msg-5", callbackMessage.MessageId);
    }

    public class TestMessage
    {
        public string Name { get; set; } = string.Empty;
        public int Value { get; set; }
    }
}
