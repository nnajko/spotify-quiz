using Application.Common.DTOs;
using Application.Common.Interfaces;

namespace Application.Common.Previews;

/// <summary>Swaps expiring preview links in a quiz for fresh ones before it's played.</summary>
public static class QuizPreviewRefresh
{
    /// <summary>A live game or a party round may last a few hours; links must stay valid that long.</summary>
    public static readonly TimeSpan PlayDuration = TimeSpan.FromHours(4);

    public static async Task<QuizDto> ApplyAsync(QuizDto quiz, IPreviewRefresher refresher, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(quiz);
        ArgumentNullException.ThrowIfNull(refresher);

        var expiring = quiz.Sections
            .SelectMany(s => s.Questions)
            .Select(q => q.Song)
            .Where(s => s is not null && PreviewUrlExpiry.NeedsRefresh(s.PreviewUrl, now, PlayDuration))
            .Select(s => s!.Id)
            .Distinct()
            .ToList();
        if (expiring.Count == 0)
        {
            return quiz;
        }

        var fresh = await refresher.RefreshExpiringAsync(expiring, PlayDuration, cancellationToken).ConfigureAwait(false);
        if (fresh.Count == 0)
        {
            return quiz;
        }

        return quiz with
        {
            Sections = [.. quiz.Sections.Select(section => section with
            {
                Questions = [.. section.Questions.Select(question =>
                    question.Song is { } song && fresh.TryGetValue(song.Id, out var url)
                        ? question with { Song = song with { PreviewUrl = url } }
                        : question)]
            })]
        };
    }
}
