using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class SubmitQuizForApprovalEndpoint : ICarterModule
{
    public const string ModuleName = "SubmitQuizForApproval";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/quizzes/{id}/submit",
                async (
                    Guid id,
                    ICommandHandler<SubmitQuizForApprovalCommand, QuizSubmissionDto> commandHandler
                ) =>
                {
                    var command = new SubmitQuizForApprovalCommand
                    {
                        QuizId = id
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    if (result.IsFailure)
                    {
                        return result.ApplicationError.Code switch
                        {
                            "Quiz.NotFound" => Results.NotFound(result.ApplicationError),
                            "Quiz.NotAuthorized" => Results.Forbid(),
                            "Quiz.AlreadyPending" => Results.Conflict(result.ApplicationError),
                            "Quiz.AlreadyApproved" => Results.Conflict(result.ApplicationError),
                            "Quiz.AlreadyRejected" => Results.Conflict(result.ApplicationError),
                            _ => Results.BadRequest(result.ApplicationError)
                        };
                    }

                    return Results.Ok(result.Value);
                })
            .WithTags(Tags.Quizzes)
            .Produces<QuizSubmissionDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces<ApplicationError>(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}
