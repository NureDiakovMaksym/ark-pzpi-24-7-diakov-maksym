namespace LeakGuard.Api.Models;

public class SealType
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public string Material { get; set; } = string.Empty;

    public string? Description { get; set; }
}