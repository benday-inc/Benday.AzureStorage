using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Benday.AzureStorage.Queues;

/// <summary>
/// Listens to an Azure Storage queue and drives an <see cref="IQueueMessageHandler{T}"/> for each
/// message, layering the reusable concerns on top of <see cref="TypedQueueClient{T}"/>: a polling
/// loop with empty/active backoff, per-message elapsed-time logging, release-on-failure retry, and
/// poison-message handling once the dequeue threshold is reached.
/// </summary>
/// <remarks>
/// The type derives from <see cref="BackgroundService"/> so it integrates with the .NET generic host
/// (register with <c>AddHostedService</c> or the <c>AddQueueListener</c> helper). It does not require a
/// host, however: any application — including a console or CLI app — can construct it and call
/// <see cref="BackgroundService.StartAsync"/>/<see cref="BackgroundService.StopAsync"/> for the
/// continuous loop, or <see cref="RunOnceAsync"/> for a single triggered pass (for example, an Azure
/// Container Apps job started per queued message).
/// </remarks>
/// <typeparam name="T">The reference type of the deserialized message body.</typeparam>
public class TypedQueueListener<T> : BackgroundService where T : class
{
    private readonly TypedQueueClient<T> _client;
    private readonly IQueueMessageHandler<T> _handler;
    private readonly TypedQueueListenerOptions<T> _options;
    private readonly ILogger<TypedQueueListener<T>> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TypedQueueListener{T}"/> class.
    /// </summary>
    /// <param name="client">The typed queue client used to receive, complete, release, and poison messages.</param>
    /// <param name="handler">The handler invoked for each received message.</param>
    /// <param name="options">Polling, visibility, heartbeat, and drain settings for this listener.</param>
    /// <param name="logger">Logger used for lifecycle, timing, and error events.</param>
    public TypedQueueListener(
        TypedQueueClient<T> client,
        IQueueMessageHandler<T> handler,
        TypedQueueListenerOptions<T> options,
        ILogger<TypedQueueListener<T>> logger)
    {
        _client = client;
        _handler = handler;
        _options = options;
        _logger = logger;
    }

    /// <summary>
    /// Gets the name of the queue this listener receives from.
    /// </summary>
    public string QueueName => _client.QueueName;

    /// <summary>
    /// Performs a single triggered pass over the queue. Handles one message and returns, or — when
    /// <see cref="TypedQueueListenerOptions.DrainUntilEmpty"/> is set — keeps handling until the queue
    /// is empty or cancellation is requested. Intended for one-shot invocations such as an Azure
    /// Container Apps job and for unit tests.
    /// </summary>
    /// <param name="cancellationToken">A token used to stop draining early.</param>
    /// <returns>A task that resolves to the number of messages received and acted upon (processed, failed, or poisoned).</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        var handled = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            var outcome = await ProcessNextMessageAsync(cancellationToken);

            if (outcome == QueueMessageOutcome.Empty)
            {
                break;
            }

            handled++;

            if (!_options.DrainUntilEmpty)
            {
                break;
            }
        }

        return handled;
    }

    /// <summary>
    /// Runs the continuous polling loop until the supplied token is canceled, applying the empty or
    /// active polling interval between passes and emitting periodic heartbeat log entries. Called by
    /// the host through <see cref="BackgroundService"/>.
    /// </summary>
    /// <param name="stoppingToken">A token signaled when the host is shutting the service down.</param>
    /// <returns>A task that completes when the loop exits.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Queue listener '{QueueName}': starting.", QueueName);

        var heartbeat = Stopwatch.StartNew();

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                QueueMessageOutcome outcome;

                try
                {
                    outcome = await ProcessNextMessageAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // A failure outside the handler (receiving, or moving to the poison queue) is
                    // usually a transient storage error. Letting it escape would fault the service
                    // and stop the host, so log it and back off for the empty-queue interval.
                    _logger.LogError(ex,
                        "Queue listener '{QueueName}': error polling the queue; retrying after the empty-queue interval.",
                        QueueName);

                    outcome = QueueMessageOutcome.Empty;
                }

                if (_options.HeartbeatInterval > TimeSpan.Zero &&
                    heartbeat.Elapsed >= _options.HeartbeatInterval)
                {
                    _logger.LogInformation("Queue listener '{QueueName}': running.", QueueName);
                    heartbeat.Restart();
                }

                var delay = outcome == QueueMessageOutcome.Empty
                    ? _options.PollingIntervalWhenEmpty
                    : _options.PollingIntervalWhenActive;

                try
                {
                    await Task.Delay(delay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
        finally
        {
            _logger.LogInformation("Queue listener '{QueueName}': stopped.", QueueName);
        }
    }

    /// <summary>
    /// Receives at most one message and runs it through the poison check and handler, timing the
    /// handler and completing or releasing the message based on the outcome.
    /// </summary>
    /// <param name="cancellationToken">A token passed to the handler and used to unwind on shutdown.</param>
    /// <returns>A task that resolves to the outcome of this single receive-and-process cycle.</returns>
    protected virtual async Task<QueueMessageOutcome> ProcessNextMessageAsync(
        CancellationToken cancellationToken)
    {
        var message = await _client.ReceiveAsync(_options.VisibilityTimeout);

        if (message == null)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug("Queue listener '{QueueName}': no messages available.", QueueName);
            }

            return QueueMessageOutcome.Empty;
        }

        if (await _client.MoveToPoisonIfNeededAsync(message))
        {
            _logger.LogWarning(
                "Queue listener '{QueueName}': message {MessageId} moved to poison queue after {DequeueCount} attempts.",
                QueueName, message.MessageId, message.DequeueCount);

            return QueueMessageOutcome.Poisoned;
        }

        var stopwatch = Stopwatch.StartNew();

        try
        {
            _logger.LogInformation(
                "Queue listener '{QueueName}': processing message {MessageId} (dequeue count {DequeueCount})...",
                QueueName, message.MessageId, message.DequeueCount);

            await _handler.HandleAsync(message, cancellationToken);

            stopwatch.Stop();

            await _client.CompleteAsync(message);

            _logger.LogInformation(
                "Queue listener '{QueueName}': completed message {MessageId} in {ElapsedMilliseconds} ms.",
                QueueName, message.MessageId, stopwatch.ElapsedMilliseconds);

            return QueueMessageOutcome.Processed;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();

            _logger.LogInformation(
                "Queue listener '{QueueName}': processing of message {MessageId} canceled after {ElapsedMilliseconds} ms; releasing.",
                QueueName, message.MessageId, stopwatch.ElapsedMilliseconds);

            await SafeReleaseAsync(message);

            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            _logger.LogError(ex,
                "Queue listener '{QueueName}': error processing message {MessageId} after {ElapsedMilliseconds} ms; releasing for retry.",
                QueueName, message.MessageId, stopwatch.ElapsedMilliseconds);

            await SafeReleaseAsync(message);

            return QueueMessageOutcome.Failed;
        }
    }

    private async Task SafeReleaseAsync(TypedQueueMessage<T> message)
    {
        try
        {
            await _client.ReleaseAsync(message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Queue listener '{QueueName}': failed to release message {MessageId}; it will remain invisible until its visibility timeout expires.",
                QueueName, message.MessageId);
        }
    }
}
