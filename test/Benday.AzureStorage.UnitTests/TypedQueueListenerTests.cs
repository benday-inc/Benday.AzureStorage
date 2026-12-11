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

public class TypedQueueListenerTests
{
    private readonly Mock<QueueClient> _mockQueueClient;
    private readonly Mock<QueueClient> _mockPoisonQueueClient;
    private readonly TypedQueueClient<TestMessage> _client;
    private readonly RecordingHandler _handler;
    private readonly TypedQueueListenerOptions<TestMessage> _listenerOptions;

    public TypedQueueListenerTests()
    {
        _mockQueueClient = new Mock<QueueClient>();
        _mockPoisonQueueClient = new Mock<QueueClient>();

        var mockFactory = new Mock<QueueClientFactory>(
            new Configuration.AzureStorageConfig());

        mockFactory
            .Setup(f => f.GetClient("test-queue", false))
            .Returns(_mockQueueClient.Object);
        mockFactory
            .Setup(f => f.GetClient("test-queue", true))
            .Returns(_mockPoisonQueueClient.Object);

        var queueOptions = new TypedQueueOptions<TestMessage>
        {
            QueueName = "test-queue",
            MaxDequeueCount = 5
        };

        _client = new TypedQueueClient<TestMessage>(
            mockFactory.Object,
            queueOptions,
            Mock.Of<ILogger>());

        _handler = new RecordingHandler();

        _listenerOptions = new TypedQueueListenerOptions<TestMessage>();
    }

    private TypedQueueListener<TestMessage> CreateListener() =>
        new(_client, _handler, _listenerOptions,
            Mock.Of<ILogger<TypedQueueListener<TestMessage>>>());

    [Fact]
    public async Task RunOnce_WithMessage_InvokesHandlerAndCompletes()
    {
        SetupReceive(MakeMessage("msg-1", "pop-1", new TestMessage { Name = "a", Value = 1 }, 1));
        SetupDelete("msg-1", "pop-1");

        var count = await CreateListener().RunOnceAsync();

        Assert.Equal(1, count);
        Assert.Single(_handler.Handled);
        Assert.Equal("a", _handler.Handled[0].Body!.Name);
        _mockQueueClient.Verify(c => c.DeleteMessageAsync("msg-1", "pop-1", default), Times.Once);
    }

    [Fact]
    public async Task RunOnce_EmptyQueue_DoesNotInvokeHandler()
    {
        _mockQueueClient
            .Setup(c => c.ReceiveMessageAsync(It.IsAny<TimeSpan?>(), default))
            .ReturnsAsync(Response.FromValue<QueueMessage>(null!, Mock.Of<Response>()));

        var count = await CreateListener().RunOnceAsync();

        Assert.Equal(0, count);
        Assert.Empty(_handler.Handled);
    }

    [Fact]
    public async Task RunOnce_HandlerThrows_ReleasesMessageAndDoesNotDelete()
    {
        _handler.ThrowOnHandle = true;

        SetupReceive(MakeMessage("msg-2", "pop-2", new TestMessage { Name = "b", Value = 2 }, 1));
        SetupUpdate("msg-2", "pop-2");

        var count = await CreateListener().RunOnceAsync();

        Assert.Equal(1, count);
        _mockQueueClient.Verify(
            c => c.UpdateMessageAsync("msg-2", "pop-2", It.IsAny<string>(), It.IsAny<TimeSpan>(), default),
            Times.Once);
        _mockQueueClient.Verify(
            c => c.DeleteMessageAsync("msg-2", "pop-2", default), Times.Never);
    }

    [Fact]
    public async Task Execute_ReceiveThrows_KeepsPollingInsteadOfFaulting()
    {
        _listenerOptions.PollingIntervalWhenEmpty = TimeSpan.FromMilliseconds(10);

        var calls = 0;
        var polledAgain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _mockQueueClient
            .Setup(c => c.ReceiveMessageAsync(It.IsAny<TimeSpan?>(), default))
            .Returns(() =>
            {
                if (Interlocked.Increment(ref calls) == 1)
                {
                    throw new RequestFailedException("transient storage failure");
                }

                polledAgain.TrySetResult();

                return Task.FromResult(
                    Response.FromValue<QueueMessage>(null!, Mock.Of<Response>()));
            });

        var cancellationToken = TestContext.Current.CancellationToken;
        var listener = CreateListener();

        await listener.StartAsync(cancellationToken);
        await polledAgain.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        await listener.StopAsync(cancellationToken);

        Assert.True(listener.ExecuteTask!.IsCompletedSuccessfully);
        Assert.Empty(_handler.Handled);
    }

    [Fact]
    public async Task RunOnce_AtDequeueThreshold_MovesToPoisonWithoutHandling()
    {
        SetupReceive(MakeMessage("msg-3", "pop-3", new TestMessage { Name = "c", Value = 3 }, 5));

        var raw = ToBase64(new TestMessage { Name = "c", Value = 3 });
        var sendReceipt = QueuesModelFactory.SendReceipt(
            "poison-1", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(7),
            "pop-poison", DateTimeOffset.UtcNow);
        _mockPoisonQueueClient
            .Setup(c => c.SendMessageAsync(raw))
            .ReturnsAsync(Response.FromValue(sendReceipt, Mock.Of<Response>()));
        SetupDelete("msg-3", "pop-3");

        var count = await CreateListener().RunOnceAsync();

        Assert.Equal(1, count);
        Assert.Empty(_handler.Handled);
        _mockPoisonQueueClient.Verify(c => c.SendMessageAsync(raw), Times.Once);
        _mockQueueClient.Verify(c => c.DeleteMessageAsync("msg-3", "pop-3", default), Times.Once);
    }

    [Fact]
    public async Task RunOnce_DefaultSingleMessage_StopsAfterOneEvenWhenMoreAvailable()
    {
        _mockQueueClient
            .SetupSequence(c => c.ReceiveMessageAsync(It.IsAny<TimeSpan?>(), default))
            .ReturnsAsync(Response.FromValue(
                MakeMessage("msg-a", "pop-a", new TestMessage { Name = "a", Value = 1 }, 1), Mock.Of<Response>()))
            .ReturnsAsync(Response.FromValue(
                MakeMessage("msg-b", "pop-b", new TestMessage { Name = "b", Value = 2 }, 1), Mock.Of<Response>()));

        _mockQueueClient
            .Setup(c => c.DeleteMessageAsync(It.IsAny<string>(), It.IsAny<string>(), default))
            .ReturnsAsync(Mock.Of<Response>());

        var count = await CreateListener().RunOnceAsync();

        Assert.Equal(1, count);
        Assert.Single(_handler.Handled);
        Assert.Equal("msg-a", _handler.Handled[0].MessageId);
    }

    [Fact]
    public async Task RunOnce_DrainUntilEmpty_ProcessesAllMessages()
    {
        _listenerOptions.DrainUntilEmpty = true;

        _mockQueueClient
            .SetupSequence(c => c.ReceiveMessageAsync(It.IsAny<TimeSpan?>(), default))
            .ReturnsAsync(Response.FromValue(
                MakeMessage("msg-a", "pop-a", new TestMessage { Name = "a", Value = 1 }, 1), Mock.Of<Response>()))
            .ReturnsAsync(Response.FromValue(
                MakeMessage("msg-b", "pop-b", new TestMessage { Name = "b", Value = 2 }, 1), Mock.Of<Response>()))
            .ReturnsAsync(Response.FromValue<QueueMessage>(null!, Mock.Of<Response>()));

        _mockQueueClient
            .Setup(c => c.DeleteMessageAsync(It.IsAny<string>(), It.IsAny<string>(), default))
            .ReturnsAsync(Mock.Of<Response>());

        var count = await CreateListener().RunOnceAsync();

        Assert.Equal(2, count);
        Assert.Equal(2, _handler.Handled.Count);
        _mockQueueClient.Verify(c => c.DeleteMessageAsync("msg-a", "pop-a", default), Times.Once);
        _mockQueueClient.Verify(c => c.DeleteMessageAsync("msg-b", "pop-b", default), Times.Once);
    }

    private void SetupReceive(QueueMessage message)
    {
        _mockQueueClient
            .Setup(c => c.ReceiveMessageAsync(It.IsAny<TimeSpan?>(), default))
            .ReturnsAsync(Response.FromValue(message, Mock.Of<Response>()));
    }

    private void SetupDelete(string messageId, string popReceipt)
    {
        _mockQueueClient
            .Setup(c => c.DeleteMessageAsync(messageId, popReceipt, default))
            .ReturnsAsync(Mock.Of<Response>());
    }

    private void SetupUpdate(string messageId, string popReceipt)
    {
        var updateReceipt = QueuesModelFactory.UpdateReceipt(
            "next-pop", DateTimeOffset.UtcNow.AddSeconds(5));
        _mockQueueClient
            .Setup(c => c.UpdateMessageAsync(
                messageId, popReceipt, It.IsAny<string>(), It.IsAny<TimeSpan>(), default))
            .ReturnsAsync(Response.FromValue(updateReceipt, Mock.Of<Response>()));
    }

    private static string ToBase64(TestMessage message) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message)));

    private static QueueMessage MakeMessage(
        string messageId, string popReceipt, TestMessage body, long dequeueCount) =>
        QueuesModelFactory.QueueMessage(
            messageId, popReceipt, ToBase64(body), dequeueCount,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddSeconds(90));

    private class RecordingHandler : IQueueMessageHandler<TestMessage>
    {
        public List<TypedQueueMessage<TestMessage>> Handled { get; } = new();
        public bool ThrowOnHandle { get; set; }

        public Task HandleAsync(TypedQueueMessage<TestMessage> message, CancellationToken cancellationToken)
        {
            Handled.Add(message);

            if (ThrowOnHandle)
            {
                throw new InvalidOperationException("handler failure");
            }

            return Task.CompletedTask;
        }
    }

    public class TestMessage
    {
        public string Name { get; set; } = string.Empty;
        public int Value { get; set; }
    }
}
