using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Sections.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Sections;

public sealed class CreateSectionRequest
{
    public required string Title { get; init; }
    public required string Description { get; init; }
}

public sealed class CreateSectionEndpoint : ICarterModule
{
    public const string ModuleName = "CreateSection";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/sections", async (
            CreateSectionRequest request,
            ICommandHandler<CreateSectionCommand, SectionDto> commandHandler) =>
        {
            var command = new CreateSectionCommand
            {
                Title = request.Title,
                Description = request.Description
            };

            var result = await commandHandler.Handle(command, CancellationToken.None).ConfigureAwait(false);
            return result.IsFailure
                ? Results.BadRequest(result.ApplicationError)
                : Results.Ok(result.Value);
        })
        .WithTags(Tags.Sections)
        .Produces<SectionDto>()
        .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .RequireAuthorization("Admin")
        .WithName(ModuleName);
    }
}