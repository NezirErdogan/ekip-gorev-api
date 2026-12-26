using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TaskApi.Domain;

namespace TaskApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<StatusChange> StatusChanges => Set<StatusChange>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // SQLite has no date type; plain seconds let the report subtract and average times in SQL.
        configuration.Properties<DateTimeOffset>().HaveConversion<UnixSecondsConverter>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasData(
            new User { Id = 1, Name = "Ayşe", Role = Role.Manager },
            new User { Id = 2, Name = "Mehmet", Role = Role.Member },
            new User { Id = 3, Name = "Zeynep", Role = Role.Member },
            new User { Id = 4, Name = "Can", Role = Role.Member });

        model.Entity<TaskItem>(task =>
        {
            task.Property(t => t.Title).HasMaxLength(TaskItem.MaxTitleLength);
            task.HasOne(t => t.Assignee).WithMany().HasForeignKey(t => t.AssigneeId).OnDelete(DeleteBehavior.Restrict);
            task.HasMany(t => t.Subtasks).WithOne().IsRequired();
            task.HasMany(t => t.StatusChanges).WithOne().HasForeignKey(c => c.TaskItemId);

            // Holds every column the workload report reads, so the report never touches the table.
            task.HasIndex(t => new { t.AssigneeId, t.Status, t.DueDate, t.StartedAt, t.CompletedAt });
        });

        model.Entity<Subtask>().ToTable("Subtasks");

        model.Entity<StatusChange>()
            .HasOne(c => c.ChangedBy).WithMany().HasForeignKey(c => c.ChangedById).OnDelete(DeleteBehavior.Restrict);
    }

    private class UnixSecondsConverter() : ValueConverter<DateTimeOffset, long>(
        value => value.ToUnixTimeSeconds(),
        seconds => DateTimeOffset.FromUnixTimeSeconds(seconds));
}
