using System.Linq.Expressions;
using BobSite.Data.Entities;
using BobSite.Tenancy;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext? tenantContext = null)
    : IdentityDbContext<ApplicationUser>(options), IDataProtectionKeyContext
{
    /// <summary>
    /// Band used by the global query filters. Null outside a band request
    /// (startup tasks, CLI commands), in which case band-scoped queries return nothing;
    /// use IgnoreQueryFilters() deliberately in those places.
    /// </summary>
    public int? CurrentBandId => tenantContext?.Tenant?.BandId;

    public DbSet<Band> Bands => Set<Band>();
    public DbSet<BandDomain> BandDomains => Set<BandDomain>();
    public DbSet<BandLanguage> BandLanguages => Set<BandLanguage>();
    public DbSet<SitePage> SitePages => Set<SitePage>();
    public DbSet<PageContent> PageContents => Set<PageContent>();
    public DbSet<PageWording> PageWordings => Set<PageWording>();
    public DbSet<PageEntry> PageEntries => Set<PageEntry>();
    public DbSet<PageEntryText> PageEntryTexts => Set<PageEntryText>();
    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();
    public DbSet<SocialLink> SocialLinks => Set<SocialLink>();
    public DbSet<ShopLink> ShopLinks => Set<ShopLink>();
    public DbSet<ShopLinkTranslation> ShopLinkTranslations => Set<ShopLinkTranslation>();
    public DbSet<Subscriber> Subscribers => Set<Subscriber>();
    public DbSet<SubscriberPage> SubscriberPages => Set<SubscriberPage>();
    public DbSet<GameScore> GameScores => Set<GameScore>();
    public DbSet<RegistrationInvite> RegistrationInvites => Set<RegistrationInvite>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Band>(e =>
        {
            e.HasIndex(b => b.Slug).IsUnique();
            e.HasMany(b => b.Domains).WithOne(d => d.Band).HasForeignKey(d => d.BandId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(b => b.Languages).WithOne().HasForeignKey(l => l.BandId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BandDomain>().HasIndex(d => d.HostName).IsUnique();
        builder.Entity<BandLanguage>().HasIndex(l => new { l.BandId, l.Culture }).IsUnique();

        builder.Entity<SitePage>(e =>
        {
            e.HasIndex(p => new { p.BandId, p.PageKey }).IsUnique();
            e.HasOne<Band>().WithMany().HasForeignKey(p => p.BandId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PageContent>(e =>
        {
            e.HasIndex(p => new { p.BandId, p.PageKey, p.Culture }).IsUnique();
            e.HasOne<Band>().WithMany().HasForeignKey(p => p.BandId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PageWording>(e =>
        {
            e.HasIndex(p => new { p.BandId, p.PageKey, p.Culture }).IsUnique();
            e.HasOne<Band>().WithMany().HasForeignKey(p => p.BandId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PageEntry>(e =>
        {
            e.HasIndex(p => new { p.BandId, p.PageKey, p.SortOrder });
            e.HasOne<Band>().WithMany().HasForeignKey(p => p.BandId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(p => p.Texts).WithOne(t => t.Entry).HasForeignKey(t => t.EntryId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PageEntryText>().HasIndex(t => new { t.EntryId, t.Culture }).IsUnique();

        builder.Entity<MediaFile>(e =>
        {
            e.HasIndex(m => new { m.BandId, m.FileName }).IsUnique();
            e.HasOne<Band>().WithMany().HasForeignKey(m => m.BandId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SocialLink>(e =>
        {
            e.HasIndex(s => new { s.BandId, s.Platform }).IsUnique();
            e.HasOne<Band>().WithMany().HasForeignKey(s => s.BandId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ShopLink>(e =>
        {
            e.HasIndex(s => new { s.BandId, s.Category, s.SortOrder });
            e.HasOne<Band>().WithMany().HasForeignKey(s => s.BandId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(s => s.Translations).WithOne(t => t.ShopLink).HasForeignKey(t => t.ShopLinkId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ShopLinkTranslation>().HasIndex(t => new { t.ShopLinkId, t.Culture }).IsUnique();

        builder.Entity<Subscriber>(e =>
        {
            e.HasIndex(s => new { s.BandId, s.NormalizedEmail }).IsUnique();
            e.HasOne<Band>().WithMany().HasForeignKey(s => s.BandId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(s => s.Pages).WithOne(p => p.Subscriber).HasForeignKey(p => p.SubscriberId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SubscriberPage>(e =>
        {
            e.HasIndex(p => new { p.SubscriberId, p.PageKey }).IsUnique();
            // Same band filter as its subscriber, so a direct query never sees another band's rows.
            e.HasQueryFilter(p => p.Subscriber.BandId == CurrentBandId);
        });

        builder.Entity<GameScore>(e =>
        {
            e.HasIndex(s => new { s.BandId, s.Score });
            e.HasOne<Band>().WithMany().HasForeignKey(s => s.BandId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<RegistrationInvite>(e =>
        {
            e.HasIndex(i => i.CodeHash).IsUnique();
            e.HasOne<Band>().WithMany().HasForeignKey(i => i.BandId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ApplicationUser>(e =>
        {
            e.HasIndex(u => u.BandId);
            e.HasOne(u => u.Band).WithMany().HasForeignKey(u => u.BandId).OnDelete(DeleteBehavior.Restrict);
        });

        // Every band-scoped entity only ever sees rows for the current band.
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(IBandScoped).IsAssignableFrom(entityType.ClrType))
            {
                typeof(AppDbContext)
                    .GetMethod(nameof(ApplyBandFilter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .MakeGenericMethod(entityType.ClrType)
                    .Invoke(this, [builder]);
            }
        }
    }

    private void ApplyBandFilter<T>(ModelBuilder builder) where T : class, IBandScoped
    {
        Expression<Func<T, bool>> filter = e => e.BandId == CurrentBandId;
        builder.Entity<T>().HasQueryFilter(filter);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampBandIds();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampBandIds();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Sets BandId on new rows, and refuses to write rows belonging to another band
    /// while serving a band request (defence in depth against tenant leaks).
    /// </summary>
    private void StampBandIds()
    {
        var current = CurrentBandId;
        foreach (var entry in ChangeTracker.Entries<IBandScoped>())
        {
            // A temporary value means EF will fill BandId from a parent Band being inserted alongside.
            if (entry.Property(e => e.BandId).IsTemporary) continue;

            if (entry.State == EntityState.Added && entry.Entity.BandId == 0)
            {
                entry.Entity.BandId = current ?? throw new InvalidOperationException(
                    $"Cannot add {entry.Entity.GetType().Name} without a BandId outside a band request.");
            }

            if (current is not null
                && entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                && entry.Entity.BandId != current)
            {
                throw new InvalidOperationException(
                    $"Attempted to write {entry.Entity.GetType().Name} for band {entry.Entity.BandId} while serving band {current}.");
            }
        }
    }
}
