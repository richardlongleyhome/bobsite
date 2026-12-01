namespace BobSite.Data.Entities;

/// <summary>
/// Marks an entity as belonging to a single band. The DbContext automatically
/// filters queries to the current band and stamps BandId on insert.
/// </summary>
public interface IBandScoped
{
    int BandId { get; set; }
}
