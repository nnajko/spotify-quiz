using Api.Common.Constants;

using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Carter;

namespace Api.Features.Quizzes;

public sealed class GetPendingQuizzesEndpoint : ICarterModule
{
    public const string ModuleName = "GetPendingQuizzes";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/quizzes/pending",
                async (
                    IJobStatusService jobStatusService,
                    ICurrentUser currentUser,
                    CancellationToken cancellationToken) =>
                {
                    if (currentUser.UserId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var pendingQuizzes = await jobStatusService
                        .GetPendingQuizzesForUserAsync(currentUser.UserId.Value, cancellationToken)
                        .ConfigureAwait(false);

                    return Results.Ok(pendingQuizzes);
                })
            .WithTags(Tags.Quizzes)
            .Produces<IReadOnlyList<PendingQuiz>>()
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}
