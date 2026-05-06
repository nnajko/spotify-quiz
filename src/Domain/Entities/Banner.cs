using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// Marketing/announcement banner shown above the site navbar.
/// At most one banner has IsActive == true at a time.
/// </summary>
public class Banner : BaseAuditableEntity
{
    public required string Text { get; set; }

    public bool IsActive { get; set; }

    /// <summary>Optional link URL for the banner. If set, the banner renders as a clickable call-to-action.</summary>
    public string? LinkUrl { get; set; }

    /// <summary>Optional label shown next to the banner text when LinkUrl is set. Falls back to the text itself if null.</summary>
    public string? LinkLabel { get; set; }
}
