using System.Collections.ObjectModel;

using Domain.Common;

namespace Domain.Entities;

public class Question : BaseAuditableEntity
{
    public Guid SongId { get; init; }

    public required string SongQuestion { get; init; }
    public required string SongAnswer { get; init; }

    /// <summary>Position within the parent section. Lower comes first.</summary>
    public int Order { get; set; }

    public Collection<Section> Sections { get; init; } = [];
}