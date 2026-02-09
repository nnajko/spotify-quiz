using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminRegenerateCoverImageEndpoint : ICarterModule
{
    public const string ModuleName = "AdminRegenerateCoverImage";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/admin/quizzes/{id}/regenerate-cover-image",
                async (
                    Guid id,
                    ICommandHandler<RegenerateCoverImageCommand, CoverImageDto> commandHandler
                ) =>
                {
                    var command = new RegenerateCoverImageCommand
                    {
                        QuizId = id
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Admin)
            .Produces<CoverImageDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
