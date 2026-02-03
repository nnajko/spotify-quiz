using Domain.Common;
using Domain.Entities;

using SharedKernel;

namespace Application.Abstractions.Interfaces;

public interface ITokenProvider
{
    Result<string> Create(User user);
    Result<string> GenerateRefreshToken();
}