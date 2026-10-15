using Domain.Common;
using Domain.Entities;

using FluentValidation;

using SharedKernel;

namespace Application.Features.Quizzes.Commands;

internal sealed class GenerateQuizCommandValidator : AbstractValidator<GenerateQuizCommand>
{
    public const int MinSongs = QuizSongLimits.Min;
    public const int MaxSongs = QuizSongLimits.PaidTierMax;

    public GenerateQuizCommandValidator()
    {
        // Either SongIds, SpotifyTrackIds, or PlaylistUrl must be provided
        RuleFor(x => x)
            .Must(x => (x.SongIds is { Count: > 0 })
                || (x.SpotifyTrackIds is { Count: > 0 })
                || !string.IsNullOrWhiteSpace(x.PlaylistUrl)
                || (x.PlaylistUrls?.Any(u => !string.IsNullOrWhiteSpace(u)) ?? false))
            .WithMessage("Either Song IDs, Spotify Track IDs, or a playlist URL is required.");

        When(x => x.SongIds is { Count: > 0 }, () =>
        {
            RuleFor(x => x.SongIds!.Count)
                .GreaterThanOrEqualTo(MinSongs).WithMessage($"At least {MinSongs} songs are required to generate a quiz.")
                .LessThanOrEqualTo(MaxSongs).WithMessage($"Maximum {MaxSongs} songs are allowed per quiz.");
        });

        When(x => x.SpotifyTrackIds is { Count: > 0 }, () =>
        {
            RuleFor(x => x.SpotifyTrackIds!.Count)
                .GreaterThanOrEqualTo(MinSongs).WithMessage($"At least {MinSongs} songs are required to generate a quiz.")
                .LessThanOrEqualTo(MaxSongs).WithMessage($"Maximum {MaxSongs} songs are allowed per quiz.");

            RuleForEach(x => x.SpotifyTrackIds!)
                .NotEmpty().WithMessage("Spotify track identifier must not be empty.")
                .MaximumLength(36).WithMessage("Spotify track identifier must not exceed 36 characters.");
        });

        When(x => x.PlaylistUrls is { Count: > 0 }, () =>
        {
            RuleFor(x => x.PlaylistUrls!.Count)
                .LessThanOrEqualTo(GenerateQuizCommand.MaxPlaylists)
                .WithMessage($"At most {GenerateQuizCommand.MaxPlaylists} playlists can be combined in one quiz.");

            RuleForEach(x => x.PlaylistUrls!)
                .NotEmpty().WithMessage("Playlist URL must not be empty.")
                .MaximumLength(500).WithMessage("Playlist URL must not exceed 500 characters.");
        });

        RuleFor(x => x.Style)
            .IsInEnum().WithMessage("Style must be Festive, Classic or Nerdy.");

        RuleFor(x => x.Length)
            .IsInEnum().When(x => x.Length is not null).WithMessage("Length must be Short, Medium or Long.");

        RuleFor(x => x.Theme)
            .Must(SeasonCatalog.IsKnown).When(x => !string.IsNullOrWhiteSpace(x.Theme))
            .WithMessage("Unknown theme.");

        RuleFor(x => x.AddToSeason)
            .Must(SeasonCatalog.IsKnown).When(x => !string.IsNullOrWhiteSpace(x.AddToSeason))
            .WithMessage("Unknown season.");

        RuleFor(x => x.PromptGuidance)
            .Must(g => g!.Trim().Length <= Quiz.GenerationGuidanceMaxLength)
            .When(x => !string.IsNullOrWhiteSpace(x.PromptGuidance))
            .WithMessage($"Prompt guidance must not exceed {Quiz.GenerationGuidanceMaxLength} characters.");

        When(x => !string.IsNullOrWhiteSpace(x.PlaylistUrl), () =>
        {
            RuleFor(x => x.PlaylistUrl!)
                .MaximumLength(500).WithMessage("Playlist URL must not exceed 500 characters.");
        });
    }
}
