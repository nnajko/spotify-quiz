using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Sections.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Sections;

public sealed class UpdateSectionRequest
{
    public required string Title { get; init; }
    public required string Description { get; init; }
}

public sealed class UpdateSectionEndpoint : ICarterModule
{
    public const string ModuleName = "UpdateSection";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/sections/{id}",
                async (
                    Guid id,
                    UpdateSectionRequest request,
                    ICommandHandler<UpdateSectionCommand, SectionDto> commandHandler
                ) =>
                {
                    var command = new UpdateSectionCommand
                    {
                        Id = id,
                        Title = request.Title,
                        Description = request.Description
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Sections)
            .Produces<SectionDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}