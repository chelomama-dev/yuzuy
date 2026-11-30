namespace Yuzuy.Domain.Projects;

public sealed class Project
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid TeamId { get; init; }

    public required string Name { get; set; }

    public DateTimeOffset CreatedAtUtc { get; init; }
}
