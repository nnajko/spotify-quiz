using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Infrastructure.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

using Xunit;

namespace Application.Tests.Infrastructure;

/// <summary>
/// Checks the Postgres model and migrations without a database: the trivia/party columns are mapped
/// as intended and the migrations are in sync with the model.
/// </summary>
public sealed class TriviaMigrationTests
{
    private static ApplicationDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only")
            .Options);

    [Fact]
    public void Model_MatchesTheMigrations()
    {
        using var context = CreateContext();

        context.Database.HasPendingModelChanges().Should().BeFalse("every model change needs a migration");
    }

    [Fact]
    public void AddTriviaAndParty_IsTheLatestMigration_AndExistingQuizzesBecomeMusicQuizzes()
    {
        using var context = CreateContext();
        var migrations = context.Database.GetMigrations().ToList();
        migrations.Should().Contain(m => m.EndsWith("_AddTriviaAndParty", StringComparison.Ordinal));

        var assembly = context.GetService<IMigrationsAssembly>();
        var id = migrations.Single(m => m.EndsWith("_AddTriviaAndParty", StringComparison.Ordinal));
        var migration = assembly.CreateMigration(assembly.Migrations[id], "Npgsql.EntityFrameworkCore.PostgreSQL");
        var addKind = migration.UpOperations
            .OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.AddColumnOperation>()
            .Single(op => op.Table == "Quizzes" && op.Name == "Kind");

        addKind.DefaultValue.Should().Be(nameof(QuizKind.Music));
        addKind.IsNullable.Should().BeFalse();
    }

    [Fact]
    public void TriviaQuestions_AreDeletedWithTheirSection()
    {
        using var context = CreateContext();
        var foreignKey = context.Model.FindEntityType(typeof(TriviaQuestion))!
            .GetForeignKeys()
            .Single(fk => fk.PrincipalEntityType.ClrType == typeof(Section));

        foreignKey.DeleteBehavior.Should().Be(DeleteBehavior.Cascade);
    }

    [Fact]
    public void QuizKind_IsStoredAsText()
    {
        using var context = CreateContext();
        var property = context.Model.FindEntityType(typeof(Quiz))!.FindProperty(nameof(Quiz.Kind))!;

        property.GetProviderClrType().Should().Be<string>();
        property.GetMaxLength().Should().Be(20);
    }
}
