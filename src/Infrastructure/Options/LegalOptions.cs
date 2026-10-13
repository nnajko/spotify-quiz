using FluentValidation;

namespace Infrastructure.Options;

/// <summary>
/// Seller identity shown in order confirmations (Swedish e-commerce and distance-selling law).
/// Empty values are left out of the email.
/// </summary>
public sealed class LegalOptions
{
    public const string SectionName = "Legal";

    public string SellerName { get; init; } = "Niklas Blomqvist / Quizlas";

    public string? SellerEmail { get; init; }

    public string? SellerAddress { get; init; }

    public string? OrgNumber { get; init; }
}

internal sealed class LegalOptionsValidation : AbstractValidator<LegalOptions>
{
    public LegalOptionsValidation()
    {
        RuleFor(x => x.SellerName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SellerEmail).EmailAddress().MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.SellerEmail));
        RuleFor(x => x.SellerAddress).MaximumLength(300);
        RuleFor(x => x.OrgNumber).MaximumLength(30);
    }
}
