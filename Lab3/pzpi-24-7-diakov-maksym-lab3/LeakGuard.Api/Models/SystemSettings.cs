namespace LeakGuard.Api.Models;

public class SystemSettings
{
    public int Id { get; set; } = 1;

    public double DefaultHumidityThreshold { get; set; } = 80;

    public int DefaultTestDurationSeconds { get; set; } = 120;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
