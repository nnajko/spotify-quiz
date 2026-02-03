using FluentValidation;

namespace Infrastructure.Options;

public class DefaultUserOptions
{
    public const string SectionName = "DefaultUser";

    public required string Email { get; set; }
    public required string Password { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
}

internal sealed class DefaultUserOptionsValidation : AbstractValidator<DefaultUserOptions>
{
    public DefaultUserOptionsValidation()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
        RuleFor(x => x.FirstName).NotEmpty();
        RuleFor(x => x.LastName).NotEmpty();
    }
}
