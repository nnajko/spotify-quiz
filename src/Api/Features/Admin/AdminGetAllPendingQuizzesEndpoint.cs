using Api.Common.Constants;

using Application.Abstractions.Interfaces;

using Carter;

namespace Api.Features.Admin;

public sealed class AdminGetAllPendingQuizzesEndpoint : ICarterModule
{
    public const string ModuleName = "AdminGetAllPendingQuizzes";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/admin/quizzes/pending",
                async (
                    IJobStatusService jobStatusService,
                    CancellationToken cancellationToken) =>
                {
                    var pendingQuizzes = await jobStatusService
                        .GetAllPendingQuizzesAsync(cancellationToken)
                        .ConfigureAwait(false);

                    return Results.Ok(pendingQuizzes);
                })
            .WithTags(Tags.Admin)
            .Produces<IReadOnlyList<PendingQuiz>>()
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
