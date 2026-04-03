using Benday.AzureStorage.Queues;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Benday.AzureStorage.HealthChecks;

public static class HealthCheckExtensions
{
    public static IHealthChecksBuilder AddAzureQueueCheck(
        this IHealthChecksBuilder builder,
        string name,
        Action<AzureQueueHealthCheckOptions>? configure = null)
    {
        var options = new AzureQueueHealthCheckOptions();
        configure?.Invoke(options);

        if (string.IsNullOrEmpty(options.QueueName))
        {
            options.QueueName = name;
        }

        builder.Add(new HealthCheckRegistration(
            name,
            sp => new AzureQueueHealthCheck(
                sp.GetRequiredService<QueueClientFactory>(),
                options),
            failureStatus: null,
            tags: ["queue", "azure-storage"]));

        return builder;
    }
}
