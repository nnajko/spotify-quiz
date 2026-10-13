using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddQuizRatingAggregate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "RatingAverage",
                table: "Quizzes",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RatingCount",
                table: "Quizzes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Backfill the denormalized columns from existing QuizRatings rows so quizzes
            // already in the wild keep their rating display after this migration.
            migrationBuilder.Sql(@"
                UPDATE ""Quizzes"" q
                SET ""RatingCount"" = sub.cnt,
                    ""RatingAverage"" = sub.avg
                FROM (
                    SELECT ""QuizId"", COUNT(*) AS cnt, AVG(""Stars""::double precision) AS avg
                    FROM ""QuizRatings""
                    GROUP BY ""QuizId""
                ) sub
                WHERE q.""Id"" = sub.""QuizId"";
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RatingAverage",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "RatingCount",
                table: "Quizzes");
        }
    }
}
