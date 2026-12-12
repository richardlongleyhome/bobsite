namespace BobSite.Tenancy;

/// <summary>Immutable snapshot of the band being served. Cached per host name.</summary>
public sealed record TenantInfo(
    int BandId,
    string Name,
    string Slug,
    string DefaultCulture,
    IReadOnlyList<string> Cultures,
    string? BackgroundLandscape,
    string? BackgroundPortrait,
    int BackgroundDarkness,
    int BackgroundFocus,
    string? DefaultFont,
    string? Logo,
    string? BackgroundVideo,
    Data.Entities.BackgroundKind BackgroundDefault,
    IReadOnlyDictionary<string, PageBackgroundInfo> PageBackgrounds,
    Data.Entities.MenuStyle MenuStyle,
    string? MenuTextColour,
    string? MenuEdgeColour);

/// <summary>A page's background choice and its own files (only pages that don't simply follow the site are listed).</summary>
public sealed record PageBackgroundInfo(Data.Entities.PageBackgroundMode Mode, string? Picture, string? PhonePicture, string? Video);

/// <summary>The band for the current request. Scoped; set by <see cref="TenantResolutionMiddleware"/>.</summary>
public interface ITenantContext
{
    TenantInfo? Tenant { get; }
    bool HasTenant { get; }

    /// <summary>The current band. Throws if no band was resolved (should never happen inside the site).</summary>
    TenantInfo Current { get; }

    void Set(TenantInfo tenant);
}

public sealed class TenantContext : ITenantContext
{
    public TenantInfo? Tenant { get; private set; }

    public bool HasTenant => Tenant is not null;

    public TenantInfo Current => Tenant ?? throw new InvalidOperationException("No band has been resolved for this request.");

    public void Set(TenantInfo tenant)
    {
        if (Tenant is not null && Tenant.BandId != tenant.BandId)
            throw new InvalidOperationException("The band for this request has already been set.");
        Tenant = tenant;
    }
}
