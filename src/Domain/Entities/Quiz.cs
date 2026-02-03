using System.Collections.ObjectModel;

using Domain.Common;

namespace Domain.Entities;

public class Quiz : BaseAuditableEntity
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string DecisiveQuestion { get; init; }
    public required string DecisiveAnswer { get; init; }

    public Collection<Section> Sections { get; init; } = [];
}