using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Sections.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Sections;

public sealed class ReorderQuestionsRequest
{
    public required IReadOnlyList<Guid> OrderedQuestionIds { get; init; }
}

public sealed class ReorderQuestionsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/sections/{sectionId:guid}/questions/order", async (
                Guid sectionId,
                ReorderQuestionsRequest request,
                ICommandHandler<ReorderQuestionsCommand> handler) =>
            {
                var command = new ReorderQuestionsCommand
                {
                    SectionId = sectionId,
                    OrderedQuestionIds = request.OrderedQuestionIds
                };

                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.NoContent();
            })
            .WithTags(Tags.Sections)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("ReorderQuestions");
    }
}
