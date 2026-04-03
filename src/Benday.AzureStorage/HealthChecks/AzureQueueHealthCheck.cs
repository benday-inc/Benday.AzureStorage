using Benday.AzureStorage.Queues;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Benday.AzureStorage.HealthChecks;

public class AzureQueueHealthCheck : IHealthCheck
{
    private readonly QueueClientFactory _factory;
    private readonly AzureQueueHealthCheckOptions _options;

    public AzureQueueHealthCheck(
        QueueClientFactory factory,
        AzureQueueHealthCheckOptions options)
    {
        _factory = factory;
        _options = options;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var queueClient = _factory.GetClient(_options.QueueName);
        var poisonClient = _factory.GetClient(_options.QueueName, poisonQueue: true);

        var queueProps = await queueClient.GetPropertiesAsync(cancellationToken);
        var poisonProps = await poisonClient.GetPropertiesAsync(cancellationToken);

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
