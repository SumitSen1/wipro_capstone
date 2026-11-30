namespace EventManagement.Domain.Entities;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    // Navigation property
    public virtual ICollection<Event> Events { get; set; } = new List<Event>();
}
