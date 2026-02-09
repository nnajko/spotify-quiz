using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminRejectQuizRequest
{
    public required string Reason { get; init; }
}

public sealed class AdminRejectQuizEndpoint : ICarterModule
{
    public const string ModuleName = "AdminRejectQuiz";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/admin/quizzes/{id}/reject",
                async (
                    Guid id,
                    AdminRejectQuizRequest request,
                    ICommandHandler<RejectQuizCommand, QuizRejectionDto> commandHandler
                ) =>
                {
                    var command = new RejectQuizCommand
                    {
                        QuizId = id,
                        Reason = request.Reason
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    if (result.IsFailure)
                    {
                        return result.ApplicationError.Code switch
                        {
                            "Quiz.NotFound" => Results.NotFound(result.ApplicationError),
                            "Quiz.NotPending" => Results.Conflict(result.ApplicationError),
                            _ => Results.BadRequest(result.ApplicationError)
                        };
                    }

                    return Results.Ok(result.Value);
                })
            .WithTags(Tags.Admin)
            .Produces<QuizRejectionDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces<ApplicationError>(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
