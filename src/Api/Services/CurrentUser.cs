using System.Security.Claims;

using Application.Common.Interfaces;

using Domain.Enums;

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

    public bool IsAuthenticated => httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public bool IsAdmin
    {
        get
        {
            var roleClaim = httpContextAccessor.HttpContext?.User.Claims
                .FirstOrDefault(x => x.Type == ClaimTypes.Role)?.Value;

            return Enum.TryParse<UserRole>(roleClaim, out var role) && role == UserRole.Admin;
        }
    }
}