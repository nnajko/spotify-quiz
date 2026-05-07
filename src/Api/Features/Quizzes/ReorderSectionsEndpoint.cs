using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class ReorderSectionsRequest
{
    public required IReadOnlyList<Guid> OrderedSectionIds { get; init; }
}

public sealed class ReorderSectionsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/quizzes/{quizId:guid}/sections/order", async (
                Guid quizId,
                ReorderSectionsRequest request,
                ICommandHandler<ReorderSectionsCommand> handler) =>
            {
                var command = new ReorderSectionsCommand
                {
                    QuizId = quizId,
                    OrderedSectionIds = request.OrderedSectionIds
                };

                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.NoContent();
            })
            .WithTags(Tags.Quizzes)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("ReorderSections");
    }
}
