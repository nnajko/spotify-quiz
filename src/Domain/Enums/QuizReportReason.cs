namespace Domain.Enums;

/// <summary>
/// Why a player reported a quiz or one of its questions.
/// </summary>
public enum QuizReportReason
{
    /// <summary>
    /// The question states something that isn't true.
    /// </summary>
    FactuallyWrong = 0,

    /// <summary>
    /// The expected answer is wrong or ambiguous.
    /// </summary>
    WrongAnswer = 1,

    /// <summary>
    /// The content is offensive or otherwise inappropriate.
    /// </summary>
    Inappropriate = 2,

    /// <summary>
    /// Anything else, described in the comment.
    /// </summary>
    Other = 3
}
