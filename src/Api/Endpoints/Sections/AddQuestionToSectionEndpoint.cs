using Api.Common.Constants;
using Api.Contracts.Sections;

using Application.Abstractions.Messaging;
using Application.Features.Sections.Commands;

using Carter;

using Domain.Common;
using Domain.Entities;

using SharedKernel;

namespace Api.Endpoints.Sections;

internal sealed class AddQuestionToSectionEndpoint : ICarterModule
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
        .WithName(ModuleName);
    }
}