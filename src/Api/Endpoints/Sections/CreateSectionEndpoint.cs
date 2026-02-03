using Api.Common.Constants;
using Api.Contracts.Sections;

using Application.Abstractions.Messaging;
using Application.Features.Sections.Commands;

using Carter;

using Domain.Common;
using Domain.Entities;

using SharedKernel;

namespace Api.Endpoints.Sections;

internal sealed class CreateSectionEndpoint : ICarterModule
{
    public const string ModuleName = "CreateSection";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/sections", async (
            CreateSectionRequest request,
            ICommandHandler<CreateSectionCommand, Section> commandHandler) =>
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
        .Produces<Section>()
        .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
        .WithName(ModuleName);
    }
}