using System.Security.Claims;

using Application.Common.Interfaces;

using Microsoft.IdentityModel.JsonWebTokens;

namespace Api.Services;

internal sealed class CurrentUser(
    IHttpContextAccessor httpContextAccessor
) : ICurrentUser
{
    public Guid? UserId =>
        Guid.TryParse(httpContextAccessor.HttpContext?.User.Claims.FirstOrDefault(x => x.Type == JwtRegisteredClaimNames.Sub)?.Value,
            out var result)
            ? result
            : null;

    public string? Name => httpContextAccessor.HttpContext?.User.Claims.FirstOrDefault(x => x.Type == JwtRegisteredClaimNames.Name)?.Value;
    public bool IsAuthenticated => httpContextAccessor.HttpContext?.User != null;
}