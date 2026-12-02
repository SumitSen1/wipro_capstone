using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Event> Events => Set<Event>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Customize the ASP.NET Identity table names for clarity
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable(name: "Users");
            entity.Property(u => u.FullName).HasMaxLength(150).IsRequired();
        });

        // 1. Category Configuration
        builder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).HasMaxLength(100).IsRequired();
            entity.Property(c => c.Description).HasMaxLength(500);
            entity.HasIndex(c => c.Name).IsUnique();
        });

        // 2. Event Configuration
        builder.Entity<Event>(entity =>
        {
            entity.ToTable("Events");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(4000).IsRequired();
            entity.Property(e => e.Location).HasMaxLength(250).IsRequired();
            entity.Property(e => e.Capacity).IsRequired();

            // Relationships
            entity.HasOne(e => e.Category)
                  .WithMany(c => c.Events)
                  .HasForeignKey(e => e.CategoryId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Organiser)
                  .WithMany(u => u.EventsOrganised)
                  .HasForeignKey(e => e.OrganiserId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // 3. Booking Configuration
        builder.Entity<Booking>(entity =>
        {
            entity.ToTable("Bookings");
            entity.HasKey(b => b.Id);

            // Relationships
            entity.HasOne(b => b.User)
                  .WithMany(u => u.Bookings)
                  .HasForeignKey(b => b.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.Event)
                  .WithMany(e => e.Bookings)
                  .HasForeignKey(b => b.EventId)
                  .OnDelete(DeleteBehavior.Cascade);

            // Index to quickly look up user bookings per event and enforce duplicate prevention
            entity.HasIndex(b => new { b.UserId, b.EventId, b.Status });
            entity.HasIndex(b => new { b.UserId, b.EventId })
                  .IsUnique()
                  .HasFilter($"Status <> {(int)BookingStatus.Cancelled}");
        });

        // 4. Attendance Configuration (1-to-1 with Booking)
        builder.Entity<Attendance>(entity =>
        {
            entity.ToTable("Attendances");
            entity.HasKey(a => a.Id);

            entity.HasOne(a => a.Booking)
                  .WithOne(b => b.Attendance)
                  .HasForeignKey<Attendance>(a => a.BookingId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // 5. Notification Configuration
        builder.Entity<Notification>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Message).HasMaxLength(1000).IsRequired();
            entity.HasIndex(n => new { n.UserId, n.EventId, n.Type })
                  .IsUnique()
                  .HasFilter(
                      $"EventId IS NOT NULL AND Type IN ({(int)NotificationType.EventReminder24Hours}, {(int)NotificationType.EventReminder1Hour})");

            entity.HasOne(n => n.User)
                  .WithMany(u => u.Notifications)
                  .HasForeignKey(n => n.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
