namespace LeakGuard.Api.Models;

public class Container
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string SerialNumber { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public ContainerStatus Status { get; set; }
        = ContainerStatus.Available;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ImmersionTest> Tests { get; set; }
        = new List<ImmersionTest>();
}