using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Sections.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Sections;

public sealed class AddQuestionToSectionRequest
{
    public Guid SectionId { get; set; }
    public Guid QuestionId { get; set; }
}

public sealed class AddQuestionToSectionEndpoint : ICarterModule
{
    public const string ModuleName = "AddQuestionToSection";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/sections/add-question", async (
            AddQuestionToSectionRequest request,
            ICommandHandler<AddQuestionToSectionCommand> commandHandler) =>
        {
            var command = new AddQuestionToSectionCommand { QuestionId = request.QuestionId, SectionId = request.SectionId };

            var result = await commandHandler.Handle(command, CancellationToken.None).ConfigureAwait(false);
            return result.IsFailure
                ? Results.BadRequest(result.ApplicationError)
                : Results.Ok();
        })
        .WithTags(Tags.Sections)
        .Produces(StatusCodes.Status200OK)
        .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .RequireAuthorization("Admin")
        .WithName(ModuleName);
    }
}