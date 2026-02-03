using Domain.Common;

namespace Domain.Entities;

public sealed class RefreshToken : BaseEntity
{
    public required string Token { get; set; }
    public required Guid UserId { get; init; }
    public required DateTimeOffset ExpiresOnUtc { get; set; }
    public User? User { get; init; }
    
    public void Refresh(string newToken, DateTimeOffset expiresOnUtc)
    {
        Token = newToken;
        ExpiresOnUtc = expiresOnUtc;
    }
}