using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Yuzuy.Domain.Incidents;
using Yuzuy.Domain.Monitors;
using Yuzuy.Domain.Notifications;
using Yuzuy.Domain.Projects;
using Yuzuy.Domain.Teams;
using Yuzuy.Domain.Users;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class YuzuyDbContext(DbContextOptions<YuzuyDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamInvitation> TeamInvitations => Set<TeamInvitation>();
    public DbSet<AccessToken> AccessTokens => Set<AccessToken>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Monitor> Monitors => Set<Monitor>();
    public DbSet<MonitorAssertion> MonitorAssertions => Set<MonitorAssertion>();
    public DbSet<CheckResult> CheckResults => Set<CheckResult>();
    public DbSet<MonitorSnapshot> MonitorSnapshots => Set<MonitorSnapshot>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<MonitorHourlyStat> MonitorHourlyStats => Set<MonitorHourlyStat>();
    public DbSet<EmailOutboxMessage> EmailOutbox => Set<EmailOutboxMessage>();

    public DbSet<AlertChannel> AlertChannels => Set<AlertChannel>();
    public DbSet<ChannelOutboxMessage> ChannelOutbox => Set<ChannelOutboxMessage>();

    /// <summary>Entra users waiting to be deleted through Graph. No foreign key: the user row is gone.</summary>
    public DbSet<IdentityDeletion> IdentityDeletions => Set<IdentityDeletion>();

    /// <summary>Data Protection key ring, shared by the API (encrypts) and the worker (decrypts).</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(b =>
        {
            b.HasKey(u => u.Id);
            b.Property(u => u.EntraOid).HasMaxLength(128).IsRequired();
            b.HasIndex(u => u.EntraOid).IsUnique();
            b.Property(u => u.Email).HasMaxLength(256);
            b.HasIndex(u => u.Email);
            b.Property(u => u.DisplayName).HasMaxLength(128);
            b.Property(u => u.TimeZone).HasMaxLength(64);
            b.Property(u => u.Language).HasMaxLength(8);
            b.Property(u => u.QuietHoursStart).HasMaxLength(5);
            b.Property(u => u.QuietHoursEnd).HasMaxLength(5);
        });

        modelBuilder.Entity<EmailOutboxMessage>(b =>
        {
            b.ToTable("EmailOutbox");
            b.HasKey(e => e.Id);
            b.Property(e => e.AlertType).HasMaxLength(32).IsRequired();
            b.Property(e => e.MonitorName).HasMaxLength(200).IsRequired();
            b.Property(e => e.Severity).HasMaxLength(16);
            b.Property(e => e.ErrorSummary).HasMaxLength(1024);
            b.HasIndex(e => e.NextAttemptAtUtc);
            b.HasIndex(e => e.UserId);
            // Deleting an account (DELETE /api/me) drops its pending emails too.
            b.HasOne<User>()
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AlertChannel>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(c => c.Name).HasMaxLength(80).IsRequired();
            b.Property(c => c.Host).HasMaxLength(255).IsRequired();
            b.Property(c => c.Language).HasMaxLength(8).IsRequired();
            b.Property(c => c.LastError).HasMaxLength(100);
            b.HasIndex(c => c.TeamId);
            b.HasOne<Team>()
                .WithMany()
                .HasForeignKey(c => c.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ChannelOutboxMessage>(b =>
        {
            b.ToTable("ChannelOutbox");
            b.HasKey(m => m.Id);
            b.Property(m => m.AlertType).HasMaxLength(32).IsRequired();
            b.Property(m => m.MonitorName).HasMaxLength(200).IsRequired();
            b.Property(m => m.Severity).HasMaxLength(16);
            b.Property(m => m.ErrorSummary).HasMaxLength(1024);
            b.HasIndex(m => m.NextAttemptAtUtc);
            b.HasIndex(m => m.ChannelId);
            b.HasOne<AlertChannel>()
                .WithMany()
                .HasForeignKey(m => m.ChannelId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IdentityDeletion>(b =>
        {
            b.HasKey(d => d.Id);
            b.Property(d => d.EntraOid).HasMaxLength(128).IsRequired();
            b.HasIndex(d => d.NextAttemptAtUtc);
        });

        modelBuilder.Entity<Device>(b =>
        {
            b.HasKey(d => d.InstallationId);
            b.Property(d => d.Platform).HasMaxLength(16).IsRequired();
            // Tokens are case-sensitive, whatever the database's default collation is.
            b.Property(d => d.PushToken).HasMaxLength(512).UseCollation("Latin1_General_100_BIN2").IsRequired();
            b.HasIndex(d => d.PushToken);
            b.HasIndex(d => d.UserId);
            b.HasOne<User>()
                .WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Team>(b =>
        {
            b.HasKey(t => t.Id);
            b.Property(t => t.Name).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<TeamMember>(b =>
        {
            b.HasKey(m => new { m.TeamId, m.UserId });
            b.Property(m => m.Role).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.HasOne(m => m.Team)
                .WithMany(t => t.Members)
                .HasForeignKey(m => m.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(m => m.User)
                .WithMany()
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TeamInvitation>(b =>
        {
            b.HasKey(i => i.Id);
            b.Property(i => i.Email).HasMaxLength(256).IsRequired();
            b.HasIndex(i => new { i.TeamId, i.Email }).IsUnique();
            b.HasIndex(i => i.Email);
            b.HasOne(i => i.Team)
                .WithMany(t => t.Invitations)
                .HasForeignKey(i => i.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(i => i.InvitedByUser)
                .WithMany()
                .HasForeignKey(i => i.InvitedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AccessToken>(b =>
        {
            b.HasKey(t => t.Id);
            b.Property(t => t.Name).HasMaxLength(80).IsRequired();
            b.Property(t => t.Scope).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(t => t.TokenHash).HasColumnType("binary(32)").IsRequired();
            b.HasIndex(t => t.TokenHash).IsUnique();
            // The membership, not the user and the team: leaving a team deletes the tokens for it.
            b.HasOne<TeamMember>()
                .WithMany()
                .HasForeignKey(t => new { t.TeamId, t.UserId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Project>(b =>
        {
            b.HasKey(p => p.Id);
            // Explicit, so the unique name stays case-insensitive whatever the database's default collation is.
            b.Property(p => p.Name).HasMaxLength(80).UseCollation("Latin1_General_100_CI_AS").IsRequired();
            b.HasIndex(p => new { p.TeamId, p.Name }).IsUnique();
            b.HasOne<Team>()
                .WithMany()
                .HasForeignKey(p => p.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Monitor>(b =>
        {
            b.HasKey(m => m.Id);
            b.Property(m => m.Name).HasMaxLength(120).IsRequired();
            b.Property(m => m.Url).HasMaxLength(2048).IsRequired();
            b.Property(m => m.HttpMethod).HasMaxLength(8).IsRequired();
            b.Property(m => m.HeaderNamesJson).IsRequired();
            b.Property(m => m.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(m => m.SslIssuer).HasMaxLength(512);
            // The default also covers inserts from an API version that doesn't know the column, during a deploy.
            b.Property(m => m.Kind).HasConversion<string>().HasMaxLength(16).HasDefaultValue(MonitorKind.Http).IsRequired();
            b.Property(m => m.LastSignalStatus).HasConversion<string>().HasMaxLength(16);
            b.Property(m => m.GraceSeconds).HasDefaultValue(0);
            b.Property(m => m.PingTokenHash).HasColumnType("binary(32)");
            b.HasIndex(m => m.PingTokenHash).IsUnique();
            b.HasIndex(m => new { m.TeamId, m.NextRunAtUtc });
            b.HasIndex(m => m.NextRunAtUtc).HasFilter("[IsPaused] = 0");
            b.HasOne<Team>()
                .WithMany()
                .HasForeignKey(m => m.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
            // SQL Server refuses SET NULL here (second cascade path from Teams), so deleting a project
            // unassigns its monitors explicitly.
            b.HasOne<Project>()
                .WithMany()
                .HasForeignKey(m => m.ProjectId)
                .OnDelete(DeleteBehavior.NoAction);
            b.HasMany(m => m.Assertions)
                .WithOne()
                .HasForeignKey(a => a.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MonitorAssertion>(b =>
        {
            b.HasKey(a => a.Id);
            // Ids are set by the domain; without this EF would take new assertions of a tracked monitor for updates.
            b.Property(a => a.Id).ValueGeneratedNever();
            b.Property(a => a.Type).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(a => a.Operator).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(a => a.Severity).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(a => a.Target).HasMaxLength(512);
            b.Property(a => a.ExpectedValue).HasMaxLength(2048);
        });

        modelBuilder.Entity<CheckResult>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).HasColumnType("bigint").UseIdentityColumn();
            b.Property(c => c.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(c => c.ErrorSummary).HasMaxLength(1000);
            b.HasIndex(c => new { c.MonitorId, c.ExecutedAtUtc }).IncludeProperties(c => new { c.TeamId, c.Status });
            b.HasIndex(c => c.ExecutedAtUtc);
            b.HasOne<Monitor>()
                .WithMany()
                .HasForeignKey(c => c.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MonitorSnapshot>(b =>
        {
            b.HasKey(s => s.MonitorId);
            b.Property(s => s.MonitorId).ValueGeneratedNever();
            b.OwnsOne(s => s.Snapshot, snap =>
            {
                snap.Property(p => p.CapturedAtUtc).HasColumnName("CapturedAtUtc").IsRequired();
                snap.Property(p => p.HttpStatusCode).HasColumnName("HttpStatusCode");
                snap.Property(p => p.HeadersJson).HasColumnName("HeadersJson").IsRequired();
                snap.Property(p => p.Body).HasColumnName("Body").IsRequired();
                snap.Property(p => p.BodyTruncated).HasColumnName("BodyTruncated").IsRequired();
            });
            b.Navigation(s => s.Snapshot).IsRequired();
            b.HasOne<Monitor>()
                .WithOne()
                .HasForeignKey<MonitorSnapshot>(s => s.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Incident>(b =>
        {
            b.HasKey(i => i.Id);
            b.Property(i => i.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(i => i.Severity).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(i => i.ErrorSummary).HasMaxLength(1000);

            b.OwnsOne(i => i.LastOkSnapshot, snap =>
            {
                snap.Property(p => p.CapturedAtUtc).HasColumnName("LastOkCapturedAtUtc");
                snap.Property(p => p.HttpStatusCode).HasColumnName("LastOkHttpStatusCode");
                snap.Property(p => p.HeadersJson).HasColumnName("LastOkHeadersJson");
                snap.Property(p => p.Body).HasColumnName("LastOkBody");
                snap.Property(p => p.BodyTruncated).HasColumnName("LastOkBodyTruncated");
            });

            b.OwnsOne(i => i.FailureSnapshot, snap =>
            {
                snap.Property(p => p.CapturedAtUtc).HasColumnName("FailureCapturedAtUtc");
                snap.Property(p => p.HttpStatusCode).HasColumnName("FailureHttpStatusCode");
                snap.Property(p => p.HeadersJson).HasColumnName("FailureHeadersJson");
                snap.Property(p => p.Body).HasColumnName("FailureBody");
                snap.Property(p => p.BodyTruncated).HasColumnName("FailureBodyTruncated");
            });

            b.HasIndex(i => new { i.TeamId, i.StartedAtUtc });
            b.HasIndex(i => new { i.TeamId, i.MonitorId, i.StartedAtUtc });
            b.HasIndex(i => i.MonitorId).HasFilter("[Status] = 'Open'").IsUnique();
            // Only incidents that still have a snapshot, for the retention job.
            b.HasIndex(i => i.ResolvedAtUtc, "IX_Incidents_ResolvedAtUtc_WithLastOk")
                .HasFilter("[LastOkCapturedAtUtc] IS NOT NULL");
            b.HasIndex(i => i.ResolvedAtUtc, "IX_Incidents_ResolvedAtUtc_WithFailure")
                .HasFilter("[FailureCapturedAtUtc] IS NOT NULL");

            b.HasOne<Monitor>()
                .WithMany()
                .HasForeignKey(i => i.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne<User>()
                .WithMany()
                .HasForeignKey(i => i.AcknowledgedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<MonitorHourlyStat>(b =>
        {
            b.HasKey(s => new { s.MonitorId, s.BucketStartUtc });
            b.HasIndex(s => new { s.TeamId, s.MonitorId, s.BucketStartUtc });
            b.HasIndex(s => s.BucketStartUtc);
            b.HasOne<Monitor>()
                .WithMany()
                .HasForeignKey(s => s.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
