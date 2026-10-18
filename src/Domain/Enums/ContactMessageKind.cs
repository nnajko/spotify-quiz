namespace Domain.Enums;

/// <summary>
/// What a message in the admin inbox came from.
/// </summary>
public enum ContactMessageKind
{
    /// <summary>
    /// The contact form.
    /// </summary>
    Contact = 0,

    /// <summary>
    /// The "Tyck till" feedback dialog (optional rating, page and device).
    /// </summary>
    Feedback = 1
}
