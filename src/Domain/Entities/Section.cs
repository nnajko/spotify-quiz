using System.Collections.ObjectModel;

using Domain.Common;

namespace Domain.Entities;

public class Section : BaseAuditableEntity
{
    public required string Title { get; init; }
    public required string Description { get; init; }

    public Collection<Question> Questions { get; init; } = [];
    public Collection<Quiz> Quizzes { get; init; } = [];
}