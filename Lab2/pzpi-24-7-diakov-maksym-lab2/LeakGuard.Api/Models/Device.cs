namespace LeakGuard.Api.Models;

public class Device
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string SerialNumber { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime? LastSeenAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}