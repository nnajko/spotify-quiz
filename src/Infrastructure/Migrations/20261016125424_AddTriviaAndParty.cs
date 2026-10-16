using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTriviaAndParty : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPartyOnly",
                table: "Quizzes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "Quizzes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                // Every existing quiz is a music quiz.
                defaultValue: "Music");

            migrationBuilder.AddColumn<string>(
                name: "Topic",
                table: "Quizzes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TriviaQuestionId",
                table: "QuizReports",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TriviaQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CorrectAnswer = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    WrongAnswer1 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    WrongAnswer2 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    WrongAnswer3 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TriviaQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TriviaQuestions_Sections_SectionId",
                        column: x => x.SectionId,
                        principalTable: "Sections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuizReports_TriviaQuestionId",
                table: "QuizReports",
                column: "TriviaQuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_TriviaQuestions_SectionId",
                table: "TriviaQuestions",
                column: "SectionId");

            migrationBuilder.AddForeignKey(
                name: "FK_QuizReports_TriviaQuestions_TriviaQuestionId",
                table: "QuizReports",
                column: "TriviaQuestionId",
                principalTable: "TriviaQuestions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_QuizReports_TriviaQuestions_TriviaQuestionId",
                table: "QuizReports");

            migrationBuilder.DropTable(
                name: "TriviaQuestions");

            migrationBuilder.DropIndex(
                name: "IX_QuizReports_TriviaQuestionId",
                table: "QuizReports");

            migrationBuilder.DropColumn(
                name: "IsPartyOnly",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "Topic",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "TriviaQuestionId",
                table: "QuizReports");
        }
    }
}
