using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Sections.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Sections;

public sealed class RemoveQuestionFromSectionEndpoint : ICarterModule
{
    public const string ModuleName = "RemoveQuestionFromSection";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/sections/{sectionId}/questions/{questionId}",
                async (
                    Guid sectionId,
                    Guid questionId,
                    ICommandHandler<RemoveQuestionFromSectionCommand> commandHandler
                ) =>
                {
                    var command = new RemoveQuestionFromSectionCommand
                    {
                        SectionId = sectionId,
                        QuestionId = questionId
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Sections)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}