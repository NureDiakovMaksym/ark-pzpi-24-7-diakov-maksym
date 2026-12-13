namespace LeakGuard.Api.Models;

public class Measurement
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ImmersionTestId { get; set; }

    public ImmersionTest ImmersionTest { get; set; } = null!;

    public long SequenceNumber { get; set; }

    public double Temperature { get; set; }

    public double Humidity { get; set; }

    public bool WaterDetected { get; set; }

    public bool IsSimulated { get; set; }

    public DateTime RecordedAt { get; set; }

    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
}