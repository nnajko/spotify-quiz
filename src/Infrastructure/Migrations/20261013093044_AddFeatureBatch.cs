using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFeatureBatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedOnUtc",
                table: "Users",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            // Existing users would otherwise all look created "now", which breaks the 90-day cleanup
            // of unverified accounts and the re-engagement date filter. Use the earliest verification
            // token (created at registration), else the verification time, else now().
            migrationBuilder.Sql("""
                UPDATE "Users" u
                SET "CreatedOnUtc" = COALESCE(
                    (SELECT MIN(t."CreatedOnUtc") FROM "EmailVerificationTokens" t WHERE t."UserId" = u."Id"),
                    u."EmailVerifiedOnUtc",
                    now());
                """);

            migrationBuilder.AddColumn<string>(
                name: "GoogleSubject",
                table: "Users",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CollectionIntroEn",
                table: "Tags",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CollectionIntroSv",
                table: "Tags",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CollectionSortOrder",
                table: "Tags",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CollectionTitleEn",
                table: "Tags",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CollectionTitleSv",
                table: "Tags",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsCollection",
                table: "Tags",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ModerationFeedback",
                table: "Quizzes",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OriginalQuizId",
                table: "Quizzes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RemixCount",
                table: "Quizzes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long>(
                name: "AmountTotal",
                table: "ProcessedStripeEvents",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "ProcessedStripeEvents",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PackageId",
                table: "ProcessedStripeEvents",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TermsVersion",
                table: "ProcessedStripeEvents",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WithdrawalWaiverAcceptedAt",
                table: "ProcessedStripeEvents",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DailyChallenges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    IsOverridden = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyChallenges", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ModerationTerms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Term = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModerationTerms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QuizModerationReviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    QuizId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DeterministicChecksPassed = table.Column<bool>(type: "boolean", nullable: false),
                    DeterministicIssuesJson = table.Column<string>(type: "jsonb", nullable: false),
                    WordListHitsJson = table.Column<string>(type: "jsonb", nullable: false),
                    WordListHitCount = table.Column<int>(type: "integer", nullable: false),
                    AiDecision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    AiConfidence = table.Column<double>(type: "double precision", nullable: true),
                    AiCategoriesJson = table.Column<string>(type: "jsonb", nullable: false),
                    AiOffendingFieldsJson = table.Column<string>(type: "jsonb", nullable: false),
                    AiReasonForAdmin = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AiFeedbackForUser = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    AiError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ModelName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DurationMs = table.Column<int>(type: "integer", nullable: false),
                    FinalDecision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AppliedAction = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizModerationReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuizModerationReviews_Quizzes_QuizId",
                        column: x => x.QuizId,
                        principalTable: "Quizzes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QuizScores",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    QuizId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Points = table.Column<int>(type: "integer", nullable: false),
                    MaxPoints = table.Column<int>(type: "integer", nullable: false),
                    AchievedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Plays = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizScores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuizScores_Quizzes_QuizId",
                        column: x => x.QuizId,
                        principalTable: "Quizzes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuizScores_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReengagementRecipients",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    QueuedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastAttemptOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SentOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FailedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    BonusCreditGrantedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReengagementRecipients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReengagementRecipients_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DailyChallengeResults",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DailyChallengeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChallengeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    PlayerKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Marks = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyChallengeResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DailyChallengeResults_DailyChallenges_DailyChallengeId",
                        column: x => x.DailyChallengeId,
                        principalTable: "DailyChallenges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DailyChallengeResults_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DailyChallengeSongs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DailyChallengeId = table.Column<Guid>(type: "uuid", nullable: false),
                    SongId = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyChallengeSongs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DailyChallengeSongs_DailyChallenges_DailyChallengeId",
                        column: x => x.DailyChallengeId,
                        principalTable: "DailyChallenges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DailyChallengeSongs_Songs_SongId",
                        column: x => x.SongId,
                        principalTable: "Songs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_GoogleSubject",
                table: "Users",
                column: "GoogleSubject",
                unique: true,
                filter: "\"GoogleSubject\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Quizzes_OriginalQuizId",
                table: "Quizzes",
                column: "OriginalQuizId");

            migrationBuilder.CreateIndex(
                name: "IX_Credits_UserId_Source_ReengagementBonus",
                table: "Credits",
                columns: new[] { "UserId", "Source" },
                unique: true,
                filter: "\"Source\" = 'reengagement_bonus'");

            migrationBuilder.CreateIndex(
                name: "IX_DailyChallengeResults_DailyChallengeId_PlayerKey",
                table: "DailyChallengeResults",
                columns: new[] { "DailyChallengeId", "PlayerKey" },
                unique: true,
                filter: "\"PlayerKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DailyChallengeResults_DailyChallengeId_UserId",
                table: "DailyChallengeResults",
                columns: new[] { "DailyChallengeId", "UserId" },
                unique: true,
                filter: "\"UserId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DailyChallengeResults_UserId_ChallengeDate",
                table: "DailyChallengeResults",
                columns: new[] { "UserId", "ChallengeDate" });

            migrationBuilder.CreateIndex(
                name: "IX_DailyChallenges_Date",
                table: "DailyChallenges",
                column: "Date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DailyChallenges_Number",
                table: "DailyChallenges",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DailyChallengeSongs_DailyChallengeId_Position",
                table: "DailyChallengeSongs",
                columns: new[] { "DailyChallengeId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DailyChallengeSongs_SongId",
                table: "DailyChallengeSongs",
                column: "SongId");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationTerms_Kind_Term",
                table: "ModerationTerms",
                columns: new[] { "Kind", "Term" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuizModerationReviews_Created",
                table: "QuizModerationReviews",
                column: "Created");

            migrationBuilder.CreateIndex(
                name: "IX_QuizModerationReviews_QuizId_Created",
                table: "QuizModerationReviews",
                columns: new[] { "QuizId", "Created" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_QuizScores_QuizId_Points_AchievedAt",
                table: "QuizScores",
                columns: new[] { "QuizId", "Points", "AchievedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_QuizScores_QuizId_UserId",
                table: "QuizScores",
                columns: new[] { "QuizId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuizScores_UserId",
                table: "QuizScores",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReengagementRecipients_Status_QueuedOnUtc",
                table: "ReengagementRecipients",
                columns: new[] { "Status", "QueuedOnUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReengagementRecipients_UserId",
                table: "ReengagementRecipients",
                column: "UserId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Quizzes_Quizzes_OriginalQuizId",
                table: "Quizzes",
                column: "OriginalQuizId",
                principalTable: "Quizzes",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Quizzes_Quizzes_OriginalQuizId",
                table: "Quizzes");

            migrationBuilder.DropTable(
                name: "DailyChallengeResults");

            migrationBuilder.DropTable(
                name: "DailyChallengeSongs");

            migrationBuilder.DropTable(
                name: "ModerationTerms");

            migrationBuilder.DropTable(
                name: "QuizModerationReviews");

            migrationBuilder.DropTable(
                name: "QuizScores");

            migrationBuilder.DropTable(
                name: "ReengagementRecipients");

            migrationBuilder.DropTable(
                name: "DailyChallenges");

            migrationBuilder.DropIndex(
                name: "IX_Users_GoogleSubject",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Quizzes_OriginalQuizId",
                table: "Quizzes");

            migrationBuilder.DropIndex(
                name: "IX_Credits_UserId_Source_ReengagementBonus",
                table: "Credits");

            migrationBuilder.DropColumn(
                name: "CreatedOnUtc",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "GoogleSubject",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "CollectionIntroEn",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "CollectionIntroSv",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "CollectionSortOrder",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "CollectionTitleEn",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "CollectionTitleSv",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "IsCollection",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "ModerationFeedback",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "OriginalQuizId",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "RemixCount",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "AmountTotal",
                table: "ProcessedStripeEvents");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "ProcessedStripeEvents");

            migrationBuilder.DropColumn(
                name: "PackageId",
                table: "ProcessedStripeEvents");

            migrationBuilder.DropColumn(
                name: "TermsVersion",
                table: "ProcessedStripeEvents");

            migrationBuilder.DropColumn(
                name: "WithdrawalWaiverAcceptedAt",
                table: "ProcessedStripeEvents");
        }
    }
}
