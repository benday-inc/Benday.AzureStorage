using Benday.AzureStorage.Queues;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Benday.AzureStorage.HealthChecks;

/// <summary>
/// ASP.NET Core health check that reports on an Azure Storage queue by inspecting its
/// approximate message count and the depth of its associated poison queue.
/// </summary>
public class AzureQueueHealthCheck : IHealthCheck
{
    private readonly QueueClientFactory _factory;
    private readonly AzureQueueHealthCheckOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureQueueHealthCheck"/> class.
    /// </summary>
    /// <param name="factory">The factory used to resolve queue clients for the monitored queue and its poison queue.</param>
    /// <param name="options">The options that configure the queue name and health thresholds.</param>
    public AzureQueueHealthCheck(
        QueueClientFactory factory,
        AzureQueueHealthCheckOptions options)
    {
        _factory = factory;
        _options = options;
    }

    /// <summary>
    /// Evaluates the health of the configured queue based on its depth and poison queue depth
    /// relative to the configured thresholds.
    /// </summary>
    /// <param name="context">The health check context supplied by the health check framework.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A healthy, degraded, or unhealthy result, including queue and poison queue depths as data.
    /// </returns>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var queueClient = _factory.GetClient(_options.QueueName);
        var poisonClient = _factory.GetClient(_options.QueueName, poisonQueue: true);

        var queueProps = await queueClient.GetPropertiesAsync(cancellationToken);
        var poisonProps = await poisonClient.GetPropertiesAsync(cancellationToken);

        if (queueProps is null)
        {
            throw new InvalidOperationException($"{nameof(queueProps)} was null");
        }

        if (poisonProps is null)
        {
            throw new InvalidOperationException($"{nameof(poisonProps)} was null");
        }

        var queueDepth = queueProps.Value.ApproximateMessagesCount;
        var poisonDepth = poisonProps.Value.ApproximateMessagesCount;

        var data = new Dictionary<string, object>
        {
            ["queueDepth"] = queueDepth,
            ["poisonDepth"] = poisonDepth,
            ["queueName"] = _options.QueueName
        };

        if (_options.PoisonIsUnhealthy && poisonDepth > 0)
        {
            return HealthCheckResult.Unhealthy(
                $"Poison queue '{_options.QueueName}-poison' has {poisonDepth} message(s).",
                data: data);
        }

        if (queueDepth >= _options.UnhealthyThreshold)
        {
            return HealthCheckResult.Unhealthy(
                $"Queue '{_options.QueueName}' depth ({queueDepth}) >= unhealthy threshold ({_options.UnhealthyThreshold}).",
                data: data);
        }

        if (queueDepth >= _options.DegradedThreshold)
        {
            return HealthCheckResult.Degraded(
                $"Queue '{_options.QueueName}' depth ({queueDepth}) >= degraded threshold ({_options.DegradedThreshold}).",
                data: data);
        }

        return HealthCheckResult.Healthy(
            $"Queue '{_options.QueueName}' is healthy (depth: {queueDepth}).",
            data: data);
    }
}
