using Application.Common.Interfaces;

using Infrastructure.Options;

using Microsoft.Extensions.Options;

namespace Infrastructure.Services;

internal sealed class QuizSettings(IOptions<QuizOptions> options) : IQuizSettings
{
    public int RegenerationCap => options.Value.RegenerationCap;
}
