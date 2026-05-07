using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.QuizRatings.Commands;
using Application.Features.QuizRatings.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.QuizRatings;

public sealed class RateQuizRequest
{
    public int Stars { get; init; }
}

public sealed class QuizRatingEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // GET — public; logged-out users get null MyStars.
        app.MapGet("api/quizzes/{id:guid}/rating", async (
                Guid id,
                IQueryHandler<GetQuizRatingQuery, QuizRatingDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetQuizRatingQuery { QuizId = id }, cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizRatingDto>()
            .WithName("GetQuizRating");

        app.MapPut("api/quizzes/{id:guid}/rating", async (
                Guid id,
                RateQuizRequest request,
                ICommandHandler<RateQuizCommand, QuizRatingDto> handler) =>
            {
                var result = await handler.Handle(new RateQuizCommand
                {
                    QuizId = id,
                    Stars = request.Stars
                }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizRatingDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("RateQuiz");

        app.MapDelete("api/quizzes/{id:guid}/rating", async (
                Guid id,
                ICommandHandler<DeleteQuizRatingCommand, QuizRatingDto> handler) =>
            {
                var result = await handler.Handle(new DeleteQuizRatingCommand { QuizId = id }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizRatingDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("DeleteQuizRating");
    }
}
