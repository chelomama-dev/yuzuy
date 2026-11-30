using Microsoft.EntityFrameworkCore;
using Yuzuy.Domain.Teams;
using Yuzuy.Domain.Users;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class YuzuyDbContext(DbContextOptions<YuzuyDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamInvitation> TeamInvitations => Set<TeamInvitation>();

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
            b.Property(u => u.TimeZone).HasMaxLength(64).IsRequired();
            b.Property(u => u.QuietHoursStart).HasMaxLength(5);
            b.Property(u => u.QuietHoursEnd).HasMaxLength(5);
        });

        modelBuilder.Entity<Device>(b =>
        {
            b.HasKey(d => d.InstallationId);
            b.Property(d => d.Platform).HasMaxLength(16).IsRequired();
            b.Property(d => d.PushToken).HasMaxLength(512).IsRequired();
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
    }
}
