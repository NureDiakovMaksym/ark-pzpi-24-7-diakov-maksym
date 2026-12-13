namespace LeakGuard.Api.Models;

public class ImmersionTest
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ContainerId { get; set; }

    public Container Container { get; set; } = null!;

    public Guid DeviceId { get; set; }

    public Device Device { get; set; } = null!;

    public Guid SealTypeId { get; set; }

    public SealType SealType { get; set; } = null!;

    public Guid OperatorId { get; set; }

    public User Operator { get; set; } = null!;

    public Guid? PreviousTestId { get; set; }

    public ImmersionTest? PreviousTest { get; set; }

    public TestStatus Status { get; set; } = TestStatus.Planned;

    public int PlannedDurationSeconds { get; set; }

    public double HumidityThreshold { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public string? Notes { get; set; }

    public ICollection<Measurement> Measurements { get; set; }
        = new List<Measurement>();
}