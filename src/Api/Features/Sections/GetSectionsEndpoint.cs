using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Sections.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Sections;

public sealed class GetSectionsEndpoint : ICarterModule
{
    public const string ModuleName = "GetSections";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/sections", async (
                IQueryHandler<GetSectionsQuery, IReadOnlyList<SectionDto>> queryHandler) =>
            {
                var query = new GetSectionsQuery();

                var result = await queryHandler.Handle(query, CancellationToken.None).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Sections)
            .Produces<IReadOnlyList<SectionDto>>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}