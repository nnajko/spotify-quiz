using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Sections.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Sections;

public sealed class GetSectionEndpoint : ICarterModule
{
    public const string ModuleName = "GetSection";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/sections/{id}",
                async (
                    Guid id,
                    IQueryHandler<GetSectionQuery, SectionDto> queryHandler
                ) =>
                {
                    var query = new GetSectionQuery { Id = id };

                    var result = await queryHandler.Handle(query).ConfigureAwait(false);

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