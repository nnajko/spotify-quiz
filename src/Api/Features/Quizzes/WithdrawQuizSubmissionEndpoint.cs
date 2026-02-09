using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class WithdrawQuizSubmissionEndpoint : ICarterModule
{
    public const string ModuleName = "WithdrawQuizSubmission";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/quizzes/{id}/withdraw",
                async (
                    Guid id,
                    ICommandHandler<WithdrawQuizSubmissionCommand, QuizSubmissionDto> commandHandler
                ) =>
                {
                    var command = new WithdrawQuizSubmissionCommand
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
                            "Quiz.CannotWithdraw" => Results.Conflict(result.ApplicationError),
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
