using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSeasonQuizzes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GenerationGuidance",
                table: "Quizzes",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Theme",
                table: "Quizzes",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SeasonQuizzes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SeasonSlug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    QuizId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    AddedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeasonQuizzes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SeasonQuizzes_Quizzes_QuizId",
                        column: x => x.QuizId,
                        principalTable: "Quizzes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SeasonQuizzes_QuizId",
                table: "SeasonQuizzes",
                column: "QuizId");

            migrationBuilder.CreateIndex(
                name: "IX_SeasonQuizzes_SeasonSlug_QuizId",
                table: "SeasonQuizzes",
                columns: new[] { "SeasonSlug", "QuizId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SeasonQuizzes_SeasonSlug_SortOrder",
                table: "SeasonQuizzes",
                columns: new[] { "SeasonSlug", "SortOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SeasonQuizzes");

            migrationBuilder.DropColumn(
                name: "GenerationGuidance",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "Theme",
                table: "Quizzes");
        }
    }
}
