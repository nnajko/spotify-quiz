using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.Reengagement.Queries;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Reengagement.Commands;

/// <summary>
/// Sends the re-engagement email to the requesting admin so deliverability can be checked
/// before the real campaign. Creates no token and grants no credit; the link is a placeholder.
/// </summary>
public sealed record SendReengagementTestEmailCommand : ICommand<ReengagementTestEmailResultDto>
{
    /// <summary>
    /// "sv" or "en"; defaults to the admin's own language preference.
    /// </summary>
    public string? Language { get; init; }
}

internal sealed class SendReengagementTestEmailCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IEmailService emailService,
    IReengagementSettings settings
) : ICommandHandler<SendReengagementTestEmailCommand, ReengagementTestEmailResultDto>
{
    public async Task<Result<ReengagementTestEmailResultDto>> Handle(SendReengagementTestEmailCommand command, CancellationToken cancellationToken = default)
    {
        var admin = await context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (admin is null)
        {
            return Result.Failure<ReengagementTestEmailResultDto>(ReengagementErrors.AdminEmailNotFound);
        }

        var language = command.Language is "sv" or "en" ? command.Language : admin.LanguagePreference;

        var result = await emailService.SendReengagementEmailAsync(
                admin.Email,
                admin.FirstName,
                GetReengagementPreviewQueryHandler.PreviewToken,
                settings.TokenValidityDays,
                language,
                cancellationToken)
            .ConfigureAwait(false);

        return result.IsFailure
            ? Result.Failure<ReengagementTestEmailResultDto>(result.ApplicationError)
            : new ReengagementTestEmailResultDto { SentTo = admin.Email };
    }
}
