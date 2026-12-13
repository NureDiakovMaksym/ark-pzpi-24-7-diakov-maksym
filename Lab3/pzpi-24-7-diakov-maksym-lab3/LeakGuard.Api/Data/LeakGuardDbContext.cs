using LeakGuard.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeakGuard.Api.Data;

public class LeakGuardDbContext(
    DbContextOptions<LeakGuardDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Container> Containers => Set<Container>();

    public DbSet<Device> Devices => Set<Device>();

    public DbSet<SealType> SealTypes => Set<SealType>();

    public DbSet<ImmersionTest> ImmersionTests
        => Set<ImmersionTest>();

    public DbSet<Measurement> Measurements
        => Set<Measurement>();

    public DbSet<SystemSettings> SystemSettings
        => Set<SystemSettings>();

    public DbSet<AuditLog> AuditLogs
        => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<SystemSettings>(entity =>
        {
            entity.Property(x => x.Id).ValueGeneratedNever();

            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_Settings_Singleton", "\"Id\" = 1");

                t.HasCheckConstraint(
                    "CK_Settings_Humidity",
                    "\"DefaultHumidityThreshold\" BETWEEN 0 AND 100");

                t.HasCheckConstraint(
                    "CK_Settings_Duration",
                    "\"DefaultTestDurationSeconds\" BETWEEN 1 AND 86400");
            });

            entity.HasData(new SystemSettings
            {
                Id = 1,
                DefaultHumidityThreshold = 80,
                DefaultTestDurationSeconds = 120,
                UpdatedAt = new DateTime(
                    2026, 12, 13, 0, 0, 0, DateTimeKind.Utc)
            });
        });

        builder.Entity<AuditLog>(entity =>
        {
            entity.HasIndex(x => x.CreatedAt);
            entity.HasIndex(x => x.UserId);

            entity.Property(x => x.Action)
                .HasMaxLength(200).IsRequired();

            entity.Property(x => x.EntityType)
                .HasMaxLength(100).IsRequired();

            entity.Property(x => x.EntityId)
                .HasMaxLength(100);
        });

        builder.Entity<User>(entity =>
        {
            entity.HasIndex(x => x.Email).IsUnique();

            entity.Property(x => x.Name)
                .HasMaxLength(100).IsRequired();

            entity.Property(x => x.Email)
                .HasMaxLength(254).IsRequired();

            entity.Property(x => x.PasswordHash)
                .IsRequired();

            entity.Property(x => x.Role)
                .HasConversion<string>()
                .HasMaxLength(30);
        });

        builder.Entity<Container>(entity =>
        {
            entity.HasIndex(x => x.SerialNumber).IsUnique();

            entity.Property(x => x.SerialNumber)
                .HasMaxLength(100).IsRequired();

            entity.Property(x => x.Name)
                .HasMaxLength(200).IsRequired();

            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(30);
        });

        builder.Entity<Device>(entity =>
        {
            entity.HasIndex(x => x.SerialNumber).IsUnique();

            entity.Property(x => x.SerialNumber)
                .HasMaxLength(100).IsRequired();

            entity.Property(x => x.Name)
                .HasMaxLength(200).IsRequired();
        });

        builder.Entity<SealType>(entity =>
        {
            entity.HasIndex(x => x.Name).IsUnique();

            entity.Property(x => x.Name)
                .HasMaxLength(100).IsRequired();

            entity.Property(x => x.Material)
                .HasMaxLength(100).IsRequired();
        });

        builder.Entity<ImmersionTest>(entity =>
        {
            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(30);

            entity.HasOne(x => x.Container)
                .WithMany(x => x.Tests)
                .HasForeignKey(x => x.ContainerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.Device)
                .WithMany()
                .HasForeignKey(x => x.DeviceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.SealType)
                .WithMany()
                .HasForeignKey(x => x.SealTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.Operator)
                .WithMany()
                .HasForeignKey(x => x.OperatorId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.PreviousTest)
                .WithMany()
                .HasForeignKey(x => x.PreviousTestId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_Test_HumidityThreshold",
                    "\"HumidityThreshold\" BETWEEN 0 AND 100");

                t.HasCheckConstraint(
                    "CK_Test_Duration",
                    "\"PlannedDurationSeconds\" > 0");
            });
        });

        builder.Entity<Measurement>(entity =>
        {
            entity.HasIndex(x => new
            {
                x.ImmersionTestId,
                x.SequenceNumber
            }).IsUnique();

            entity.HasIndex(x => new
            {
                x.ImmersionTestId,
                x.RecordedAt
            });

            entity.HasOne(x => x.ImmersionTest)
                .WithMany(x => x.Measurements)
                .HasForeignKey(x => x.ImmersionTestId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_Measurement_Humidity",
                    "\"Humidity\" BETWEEN 0 AND 100");

                t.HasCheckConstraint(
                    "CK_Measurement_Sequence",
                    "\"SequenceNumber\" >= 0");
            });
        });
    }
}
