using System.Globalization;

using Application.Common.Models;

using Quartz;

namespace Infrastructure.Jobs;

/// <summary>
/// Stores <see cref="QuizGenerationExtras"/> in a job's data map as plain strings (like the quiz
/// style) and reads them back. Jobs queued without extras read as null.
/// </summary>
internal static class QuizGenerationExtrasJobData
{
    private const string ThemeKey = "Theme";
    private const string GuidanceKey = "PromptGuidance";
    private const string SeasonKey = "AddToSeason";
    private const string PublishKey = "PublishImmediately";
    private const string ReviewerKey = "ReviewerId";

    public static void Write(JobDataMap jobData, QuizGenerationExtras? extras)
    {
        if (extras is null)
        {
            return;
        }

        jobData.Put(ThemeKey, extras.Theme);
        jobData.Put(GuidanceKey, extras.PromptGuidance);
        jobData.Put(SeasonKey, extras.AddToSeason);
        jobData.Put(PublishKey, extras.PublishImmediately ? "true" : "false");
        jobData.Put(ReviewerKey, extras.ReviewerId?.ToString());
    }

    public static QuizGenerationExtras? Read(JobDataMap jobData)
    {
        var theme = jobData.Get(ThemeKey) as string;
        var guidance = jobData.Get(GuidanceKey) as string;
        var season = jobData.Get(SeasonKey) as string;
        var publish = string.Equals(jobData.Get(PublishKey) as string, "true", StringComparison.Ordinal);
        var reviewer = Guid.TryParse(jobData.Get(ReviewerKey) as string, CultureInfo.InvariantCulture, out var id) ? id : (Guid?)null;

        if (theme is null && guidance is null && season is null && !publish)
        {
            return null;
        }

        return new QuizGenerationExtras
        {
            Theme = theme,
            PromptGuidance = guidance,
            AddToSeason = season,
            PublishImmediately = publish,
            ReviewerId = reviewer
        };
    }
}
