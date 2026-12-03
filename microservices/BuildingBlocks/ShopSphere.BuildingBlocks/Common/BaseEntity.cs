namespace ShopSphere.BuildingBlocks;

// Every table class will inherit from this class.
// So every table gets an Id and two date columns.
public abstract class BaseEntity
{
    public int Id { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}
