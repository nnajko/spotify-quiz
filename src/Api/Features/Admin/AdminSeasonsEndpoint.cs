using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Seasons;
using Application.Features.Seasons.Commands;
using Application.Features.Seasons.Queries;

using Carter;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.Admin;

public sealed class SetSeasonQuizzesRequest
{
    public IReadOnlyList<Guid>? QuizIds { get; init; }
}

public sealed class AdminSeasonsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/seasons")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapGet("", async (
                IQueryHandler<GetAdminSeasonsQuery, IReadOnlyList<AdminSeasonDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetAdminSeasonsQuery(), cancellationToken).ConfigureAwait(false);
                return result.IsFailure ? Results.BadRequest(result.ApplicationError) : Results.Ok(result.Value);
            })
            .Produces<IReadOnlyList<AdminSeasonDto>>()
            .WithName("AdminGetSeasons");

        group.MapGet("{slug}/quizzes", async (
                string slug,
                IQueryHandler<GetAdminSeasonQuizzesQuery, IReadOnlyList<AdminSeasonQuizDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetAdminSeasonQuizzesQuery(slug), cancellationToken).ConfigureAwait(false);
                return ToResult(result);
            })
            .Produces<IReadOnlyList<AdminSeasonQuizDto>>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName("AdminGetSeasonQuizzes");

        group.MapPut("{slug}/quizzes", async (
                string slug,
                SetSeasonQuizzesRequest request,
                ICommandHandler<SetSeasonQuizzesCommand, IReadOnlyList<AdminSeasonQuizDto>> handler) =>
            {
                var command = new SetSeasonQuizzesCommand { Slug = slug, QuizIds = request.QuizIds ?? [] };
                var result = await handler.Handle(command).ConfigureAwait(false);
                return ToResult(result);
            })
            .Produces<IReadOnlyList<AdminSeasonQuizDto>>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName("AdminSetSeasonQuizzes");
    }

    private static IResult ToResult<T>(Result<T> result) =>
        result.IsSuccess
            ? Results.Ok(result.Value)
            : result.ApplicationError == SeasonErrors.NotFound
                ? Results.NotFound(result.ApplicationError)
                : Results.BadRequest(result.ApplicationError);
}
