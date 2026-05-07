namespace Application.Common.Interfaces;

/// <summary>
/// Quiz-related runtime tunables exposed to the Application layer.
/// Backed by Infrastructure's IOptions&lt;QuizOptions&gt; binding to the "Quiz" appsettings section.
/// </summary>
public interface IQuizSettings
{
    /// <summary>Maximum number of single-question regenerations allowed per quiz.</summary>
    int RegenerationCap { get; }
}
