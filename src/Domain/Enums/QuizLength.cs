namespace Domain.Enums;

/// <summary>
/// How many songs a generated quiz aims for. The user's tier can cap it further
/// (free users only get <see cref="Short"/>).
/// </summary>
// The member names are the API values ("Short", "Medium", "Long"), so CA1720's
// type-name collision is intentional here.
#pragma warning disable CA1720
public enum QuizLength
{
    /// <summary>10 songs.</summary>
    Short = 0,

    /// <summary>15 songs. The default for paying users.</summary>
    Medium = 1,

    /// <summary>25 songs.</summary>
    Long = 2
}
#pragma warning restore CA1720
