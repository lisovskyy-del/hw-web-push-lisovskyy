using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace NotificationsDemo.Models;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<PushSubscriptionEntity> PushSubscriptions => Set<PushSubscriptionEntity>();

    public DbSet<Reminder> Reminders => Set<Reminder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Notification>().ToTable("Notifications");

        // Один endpoint не можна зберегти двічі
        modelBuilder.Entity<PushSubscriptionEntity>().HasIndex(s => s.Endpoint).IsUnique();
        modelBuilder.Entity<PushSubscriptionEntity>().HasIndex(s => s.UserId);

        // Черга на відправку: рядки, для яких PushedAt ще порожній
        modelBuilder.Entity<Notification>().HasIndex(n => n.PushedAt);

        // Покриває вибірку всіх нотифікацій користувача з пагінацією:
        // WHERE UserId = @userId ORDER BY CreatedAt DESC (а також фільтр лише за UserId)
        modelBuilder.Entity<Notification>()
            .HasIndex(n => new { n.UserId, n.CreatedAt })
            .IsDescending(false, true);

        // Покриває підрахунок і вибірку непрочитаних нотифікацій із пагінацією:
        // WHERE UserId = @userId AND IsRead = 0 ORDER BY CreatedAt DESC
        modelBuilder.Entity<Notification>()
            .HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt })
            .IsDescending(false, false, true);

        var dtoConverter = new ValueConverter<DateTimeOffset, long>(
            v => v.ToUnixTimeMilliseconds(),
            v => DateTimeOffset.FromUnixTimeMilliseconds(v));

        var nullableDtoConverter = new ValueConverter<DateTimeOffset?, long?>(
            v => v.HasValue ? v.Value.ToUnixTimeMilliseconds() : null,
            v => v.HasValue ? DateTimeOffset.FromUnixTimeMilliseconds(v.Value) : null);

        modelBuilder.Entity<Reminder>(entity =>
        {
            entity.ToTable("Reminders");
            entity.Property(r => r.Text).IsRequired().HasMaxLength(200);
            entity.Property(r => r.DueAt).HasConversion(dtoConverter);
            entity.Property(r => r.SentAt).HasConversion(nullableDtoConverter);
            entity.Property(r => r.DoneAt).HasConversion(nullableDtoConverter);

            entity.HasIndex(r => new { r.DoneAt, r.SentAt, r.DueAt });
            entity.HasIndex(r => r.UserId);
        });
    }
}