using FluentAssertions;

using Infrastructure.Options;
using Infrastructure.Resources;
using Infrastructure.Services;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Xunit;

namespace Application.Tests.Features.Quizzes;

/// <summary>The "Ditt quiz är klart" email template, rendered with the real Swedish/English texts.</summary>
public sealed class QuizReadyEmailTemplateTests
{
    private static EmailService CreateService()
    {
        var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var options = Options.Create(new SmtpOptions
        {
            Host = "localhost",
            FromEmail = "noreply@quizlas.se",
            FromName = "Quizlas",
            ToEmail = "admin@quizlas.se",
            FrontendBaseUrl = new Uri("https://www.quizlas.se")
        });
        return new EmailService(options, services.GetRequiredService<IStringLocalizer<Emails>>(), NullLogger<EmailService>.Instance);
    }

    [Fact]
    public void Swedish_LinksToTheReadyPage_AndEscapesTheTitle()
    {
        var quizId = Guid.Parse("3f2b8c1e-5d4a-4b7e-9c2a-1e6f8d9a0b12");

        var email = CreateService().RenderQuizReadyEmail("Anna", quizId, "Rock & <Roll>", "sv");

        email.Subject.Should().Be("Ditt quiz \"Rock & <Roll>\" är klart");
        email.Html.Should().Contain($"https://www.quizlas.se/quizzes/{quizId}/ready");
        email.Html.Should().Contain("Rock &amp; &lt;Roll&gt;").And.NotContain("<Roll>");
        email.Html.Should().Contain("Hej Anna!").And.Contain("Öppna quizet");
        email.Html.Should().Contain("https://www.quizlas.se/settings", "the email says how to turn it off");
    }

    [Fact]
    public void English_UsesTheEnglishTexts()
    {
        var email = CreateService().RenderQuizReadyEmail("Anna", Guid.NewGuid(), "Summer hits", "en");

        email.Subject.Should().Be("Your quiz \"Summer hits\" is ready");
        email.Html.Should().Contain("Open the quiz");
    }
}
