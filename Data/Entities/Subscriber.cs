using System.ComponentModel.DataAnnotations;

namespace BobSite.Data.Entities;

/// <summary>
/// Someone on a band's mailing list, added through the public Subscribe page.
/// One row per band and email address. Sending the emails comes in a later phase.
/// </summary>
public class Subscriber : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    [MaxLength(256)]
    public required string Email { get; set; }

    /// <summary>Lower-cased email, for finding an existing subscription whatever the capitals.</summary>
    [MaxLength(256)]
    public required string NormalizedEmail { get; set; }

    /// <summary>The site language they subscribed in, so emails can be sent in that language.</summary>
    [MaxLength(20)]
    public required string Culture { get; set; }

    public DateTime SubscribedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When they confirmed the address from an email we sent. Null until email sending exists:
    /// until then nobody has proved the address is theirs, so nothing should be sent except a confirmation request.
    /// </summary>
    public DateTime? ConfirmedUtc { get; set; }

    public List<SubscriberPage> Pages { get; set; } = [];
}

/// <summary>A page whose additions a subscriber wants to hear about (a <see cref="Site.SiteMap"/> key).</summary>
public class SubscriberPage
{
    public int Id { get; set; }
    public int SubscriberId { get; set; }
    public Subscriber Subscriber { get; set; } = default!;

    [MaxLength(50)]
    public required string PageKey { get; set; }
}
