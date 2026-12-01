namespace BenefitCard.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();
}

public interface IHasTimestamps
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset? UpdatedAt { get; set; }
}

/// <summary>Optimistic concurrency token (SQL Server rowversion).</summary>
public interface IHasRowVersion
{
    byte[] RowVersion { get; set; }
}
