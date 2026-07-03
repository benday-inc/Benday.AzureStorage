using Benday.AzureStorage.Queues;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Benday.AzureStorage.HealthChecks;

/// <summary>
/// Extension methods for registering the Azure queue health check with an
/// <see cref="IHealthChecksBuilder"/>.
/// </summary>
public static class HealthCheckExtensions
{
    /// <summary>
    /// Registers an <see cref="AzureQueueHealthCheck"/> under the specified name. When the
    /// queue name is not set via the options, the check name is used as the queue name.
    /// </summary>
    /// <param name="builder">The health checks builder to register the check with.</param>
    /// <param name="name">The name of the health check, also used as the default queue name.</param>
    /// <param name="configure">An optional callback to configure the health check options.</param>
    /// <returns>The same health checks builder, to allow chaining.</returns>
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
