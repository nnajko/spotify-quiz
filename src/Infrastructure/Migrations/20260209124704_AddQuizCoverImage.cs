using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddQuizCoverImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CoverImageAuthor",
                table: "Quizzes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CoverImageAuthorUrl",
                table: "Quizzes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CoverImageThumbUrl",
                table: "Quizzes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CoverImageUrl",
                table: "Quizzes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CoverImageAuthor",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "CoverImageAuthorUrl",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "CoverImageThumbUrl",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "CoverImageUrl",
                table: "Quizzes");
        }
    }
}