namespace Benday.AzureStorage.HealthChecks;

/// <summary>
/// Options that control how <see cref="AzureQueueHealthCheck"/> evaluates the health of a queue.
/// </summary>
public class AzureQueueHealthCheckOptions
{
    /// <summary>
    /// Gets or sets the name of the queue to monitor.
    /// </summary>
    public string QueueName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the queue depth at or above which the check reports Degraded. Defaults to 50.
    /// </summary>
    public int DegradedThreshold { get; set; } = 50;

    /// <summary>
    /// Gets or sets the queue depth at or above which the check reports Unhealthy. Defaults to 200.
    /// </summary>
    public int UnhealthyThreshold { get; set; } = 200;

    /// <summary>
    /// Gets or sets a value indicating whether any messages in the poison queue cause the check
    /// to report Unhealthy. Defaults to true.
    /// </summary>
    public bool PoisonIsUnhealthy { get; set; } = true;
}
