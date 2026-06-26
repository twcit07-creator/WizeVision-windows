using Microsoft.EntityFrameworkCore;
using WizeVision.Attendance.Agent.Data.Entities;

namespace WizeVision.Attendance.Agent.Data;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<LocalSessionEntity> LocalSessions => Set<LocalSessionEntity>();

    public DbSet<OfflineQueueEntity> OfflineQueue => Set<OfflineQueueEntity>();

    public DbSet<IdleEventEntity> IdleEvents => Set<IdleEventEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureLocalSession(modelBuilder);
        ConfigureOfflineQueue(modelBuilder);
        ConfigureIdleEvent(modelBuilder);
    }

    private static void ConfigureLocalSession(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<LocalSessionEntity>();

        entity.ToTable("local_sessions");

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .ValueGeneratedNever();

        entity.Property(x => x.EmployeeCode)
            .HasMaxLength(50)
            .IsRequired();

        entity.Property(x => x.EmployeeName)
            .HasMaxLength(200)
            .IsRequired();

        entity.Property(x => x.Email)
            .HasMaxLength(200)
            .IsRequired();

        entity.Property(x => x.Role)
            .HasMaxLength(100);

        entity.Property(x => x.Department)
            .HasMaxLength(150);

        entity.Property(x => x.MachineIdentifier)
            .HasMaxLength(150)
            .IsRequired();

        entity.Property(x => x.MachineName)
            .HasMaxLength(150)
            .IsRequired();

        entity.Property(x => x.Status)
            .HasMaxLength(50)
            .IsRequired();

        entity.Property(x => x.CheckInTimeUtc)
            .HasMaxLength(50)
            .IsRequired();

        entity.Property(x => x.CheckOutTimeUtc)
            .HasMaxLength(50);

        entity.Property(x => x.LastHeartbeatTimeUtc)
            .HasMaxLength(50);

        entity.Property(x => x.CurrentIdleStartUtc)
            .HasMaxLength(50);

        entity.Property(x => x.CreatedAtUtc)
            .HasMaxLength(50)
            .IsRequired();

        entity.Property(x => x.UpdatedAtUtc)
            .HasMaxLength(50)
            .IsRequired();

        entity.HasIndex(x => x.EmployeeId);

        entity.HasIndex(x => x.Email);

        entity.HasIndex(x => x.MachineIdentifier);

        entity.HasIndex(x => x.Status);

        entity.HasIndex(x => x.RequiresResumeReason);
    }

    private static void ConfigureOfflineQueue(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<OfflineQueueEntity>();

        entity.ToTable("offline_queue");

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .ValueGeneratedNever();

        entity.Property(x => x.Endpoint)
            .HasMaxLength(200)
            .IsRequired();

        entity.Property(x => x.PayloadJson)
            .IsRequired();

        entity.Property(x => x.MachineIdentifier)
            .HasMaxLength(150)
            .IsRequired();

        entity.Property(x => x.EventTimeUtc)
            .HasMaxLength(50)
            .IsRequired();

        entity.Property(x => x.CreatedAtUtc)
            .HasMaxLength(50)
            .IsRequired();

        entity.Property(x => x.LastAttemptAtUtc)
            .HasMaxLength(50);

        entity.Property(x => x.LastError)
            .HasMaxLength(1000);

        entity.Property(x => x.AttemptCount)
            .HasDefaultValue(0);

        entity.Property(x => x.IsSynced)
            .HasDefaultValue(false);

        entity.Property(x => x.SyncedAtUtc)
            .HasMaxLength(50);

        entity.HasIndex(x => x.IsSynced);

        entity.HasIndex(x => x.EventTimeUtc);

        entity.HasIndex(x => x.MachineIdentifier);

        entity.HasIndex(x => new
        {
            x.IsSynced,
            x.AttemptCount
        });
    }

    private static void ConfigureIdleEvent(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<IdleEventEntity>();

        entity.ToTable("idle_events");

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .ValueGeneratedNever();

        entity.Property(x => x.MachineIdentifier)
            .HasMaxLength(150)
            .IsRequired();

        entity.Property(x => x.MachineName)
            .HasMaxLength(150)
            .IsRequired();

        entity.Property(x => x.IdleStartTimeUtc)
            .HasMaxLength(50)
            .IsRequired();

        entity.Property(x => x.ReturnTimeUtc)
            .HasMaxLength(50);

        entity.Property(x => x.Reason)
            .HasMaxLength(100);

        entity.Property(x => x.CreatedAtUtc)
            .HasMaxLength(50)
            .IsRequired();

        entity.Property(x => x.UpdatedAtUtc)
            .HasMaxLength(50)
            .IsRequired();

        entity.HasIndex(x => x.LocalSessionId);

        entity.HasIndex(x => x.MachineIdentifier);

        entity.HasIndex(x => x.IdleStartTimeUtc);

        entity.HasIndex(x => x.ReturnTimeUtc);

        entity.HasIndex(x => new
        {
            x.LocalSessionId,
            x.ReturnTimeUtc
        });
    }
}