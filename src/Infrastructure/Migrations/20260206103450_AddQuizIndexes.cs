using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddQuizIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Quizzes_Created_Desc",
                table: "Quizzes",
                column: "Created",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Quizzes_PublicationStatus",
                table: "Quizzes",
                column: "PublicationStatus");

            migrationBuilder.CreateIndex(
                name: "IX_Quizzes_PublicationStatus_Created",
                table: "Quizzes",
                columns: new[] { "PublicationStatus", "Created" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Quizzes_Created_Desc",
                table: "Quizzes");

            migrationBuilder.DropIndex(
                name: "IX_Quizzes_PublicationStatus",
                table: "Quizzes");

            migrationBuilder.DropIndex(
                name: "IX_Quizzes_PublicationStatus_Created",
                table: "Quizzes");
        }
    }
}