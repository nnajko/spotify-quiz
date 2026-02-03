using FluentValidation;

namespace Infrastructure.Options;

public class DbOptions
{
    public const string SectionName = "Db";

    public required string ConnectionString { get; set; }
}

internal sealed class DbOptionsValidation : AbstractValidator<DbOptions>
{
    public DbOptionsValidation()
    {
        RuleFor(x => x.ConnectionString).NotEmpty();
    }
}