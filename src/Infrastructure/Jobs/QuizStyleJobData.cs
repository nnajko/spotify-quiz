using Domain.Enums;

using Quartz;

namespace Infrastructure.Jobs;

/// <summary>
/// Reads the quiz style stored by <see cref="Services.JobTrigger"/>. Jobs queued before styles
/// existed have no value and fall back to Classic.
/// </summary>
internal static class QuizStyleJobData
{
    public static QuizStyle Read(JobDataMap jobData) =>
        jobData.Get("Style") is string value && Enum.TryParse<QuizStyle>(value, out var style) && Enum.IsDefined(style)
            ? style
            : QuizStyle.Classic;
}
