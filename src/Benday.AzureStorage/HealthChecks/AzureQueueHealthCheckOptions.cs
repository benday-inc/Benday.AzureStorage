namespace Benday.AzureStorage.HealthChecks;

public class AzureQueueHealthCheckOptions
{
    public string QueueName { get; set; } = string.Empty;
    public int DegradedThreshold { get; set; } = 50;
    public int UnhealthyThreshold { get; set; } = 200;
    public bool PoisonIsUnhealthy { get; set; } = true;
}
