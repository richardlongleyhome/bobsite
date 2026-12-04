using BobSite.Data.Entities;

namespace BobSite.Services.Entries;

public static class EntrySorting
{
    /// <summary>Today's date for expiry checks. An entry expiring today is still current until the day is over.</summary>
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>
    /// Orders entries for display. Under the expiry-date orders, entries with no expiry date
    /// never expire, so they are treated as the furthest in the future.
    /// </summary>
    public static IEnumerable<PageEntry> Sort(IEnumerable<PageEntry> entries, EntrySortMode mode) => mode switch
    {
        EntrySortMode.PostedNewestFirst => entries.OrderByDescending(e => e.PostedDate).ThenByDescending(e => e.Id),
        EntrySortMode.PostedOldestFirst => entries.OrderBy(e => e.PostedDate).ThenBy(e => e.Id),
        EntrySortMode.ExpiryLatestFirst => entries.OrderByDescending(e => e.ExpiryDate ?? DateOnly.MaxValue).ThenByDescending(e => e.Id),
        EntrySortMode.ExpiryEarliestFirst => entries.OrderBy(e => e.ExpiryDate ?? DateOnly.MaxValue).ThenBy(e => e.Id),
        _ => entries.OrderBy(e => e.SortOrder).ThenBy(e => e.Id),
    };
}
