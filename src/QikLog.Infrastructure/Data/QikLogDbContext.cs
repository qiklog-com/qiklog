using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace QikLog.Infrastructure.Data;

public sealed class QikLogDbContext(DbContextOptions<QikLogDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<LogEntryEntity> LogEntries => Set<LogEntryEntity>();

    public DbSet<ApiKeyEntity> ApiKeys => Set<ApiKeyEntity>();

    public DbSet<TenantEntity> Tenants => Set<TenantEntity>();

    public DbSet<ProcessedStripeEventEntity> ProcessedStripeEvents => Set<ProcessedStripeEventEntity>();

    public DbSet<LogLinkEntity> LogLinks => Set<LogLinkEntity>();

    /// <summary>Web's ASP.NET Core Data Protection key ring (auth cookies, antiforgery).</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DataProtectionKey>().ToTable("data_protection_keys");

        var tenant = modelBuilder.Entity<TenantEntity>();
        tenant.ToTable("tenants");
        tenant.HasKey(t => t.Id);
        tenant.Property(t => t.Name).HasMaxLength(128).IsRequired();
        tenant.Property(t => t.ZitadelOrgId).HasMaxLength(64);
        tenant.Property(t => t.Plan).HasMaxLength(32).IsRequired();
        tenant.Property(t => t.ZitadelUserId).HasMaxLength(64);
        // One org tenant per org, and one personal tenant per user. Personal tenants share
        // their org id (the sign-up org), so org uniqueness applies to org tenants only.
        tenant.HasIndex(t => t.ZitadelOrgId).IsUnique().HasFilter("\"ZitadelUserId\" IS NULL");
        tenant.HasIndex(t => t.ZitadelUserId).IsUnique().HasFilter("\"ZitadelUserId\" IS NOT NULL");
        tenant.Property(t => t.StripeCustomerId).HasMaxLength(64);
        tenant.Property(t => t.StripeSubscriptionId).HasMaxLength(64);
        tenant.HasIndex(t => t.StripeCustomerId);
        tenant.HasIndex(t => t.StripeSubscriptionId);

        var stripeEvent = modelBuilder.Entity<ProcessedStripeEventEntity>();
        stripeEvent.ToTable("processed_stripe_events");
        stripeEvent.HasKey(e => e.EventId);
        stripeEvent.Property(e => e.EventId).HasMaxLength(255);
        stripeEvent.Property(e => e.Type).HasMaxLength(128).IsRequired();

        var logLink = modelBuilder.Entity<LogLinkEntity>();
        logLink.ToTable("log_links");
        logLink.HasKey(l => l.Id);
        logLink.Property(l => l.Id).HasMaxLength(16);
        logLink.Property(l => l.CreatedAt).HasColumnType("timestamptz");
        logLink.Property(l => l.ExpiresAt).HasColumnType("timestamptz");
        logLink.HasIndex(l => l.ExpiresAt);

        var apiKey = modelBuilder.Entity<ApiKeyEntity>();
        apiKey.ToTable("api_keys");
        apiKey.HasKey(k => k.Id);
        apiKey.Property(k => k.Name).HasMaxLength(128).IsRequired();
        apiKey.Property(k => k.LookupPrefix).HasMaxLength(8).IsRequired();
        apiKey.Property(k => k.SecretHash).HasMaxLength(256).IsRequired();
        apiKey.HasIndex(k => k.LookupPrefix);
        apiKey.HasIndex(k => new { k.IsActive, k.RevokedAt });
        apiKey.Property(k => k.TenantId);
        apiKey.HasOne(k => k.Tenant)
            .WithMany(t => t.ApiKeys)
            .HasForeignKey(k => k.TenantId)
            .OnDelete(DeleteBehavior.SetNull);

        var entity = modelBuilder.Entity<LogEntryEntity>();

        entity.ToTable("log_entries");

        entity.HasKey(e => e.Id);

        entity.Property(e => e.Id)
            .UseIdentityAlwaysColumn();

        entity.Property(e => e.Source)
            .HasMaxLength(128)
            .IsRequired();

        entity.Property(e => e.Level)
            .HasConversion<short>();

        entity.Property(e => e.Message)
            .IsRequired();

        entity.Property(e => e.Timestamp)
            .HasColumnType("timestamptz");

        entity.Property(e => e.ReceivedAt)
            .HasColumnType("timestamptz");

        entity.Property(e => e.PropertiesJson)
            .HasColumnType("jsonb");

        entity.HasIndex(e => new { e.Source, e.ReceivedAt });

        entity.Property(e => e.ApiKeyId);
        entity.HasOne(e => e.ApiKey)
            .WithMany()
            .HasForeignKey(e => e.ApiKeyId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
