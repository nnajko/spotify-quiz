namespace Application.Common.Interfaces;

public interface ICurrentUser
{
    public Guid? UserId { get; }
    public string? Name { get; }
    
    public bool IsAuthenticated { get; }
}