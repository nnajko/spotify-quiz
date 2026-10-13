using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPublicationStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // First, add the new columns
            migrationBuilder.AddColumn<int>(
                name: "PublicationStatus",
                table: "Quizzes",
                type: "integer",
                nullable: false,
                defaultValue: 0); // Draft

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "Quizzes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                table: "Quizzes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedById",
                table: "Quizzes",
                type: "uuid",
                nullable: true);

            // Migrate existing data: set IsPublic = true quizzes to PendingApproval (1)
            // Draft = 0, PendingApproval = 1, Approved = 2, Rejected = 3
            migrationBuilder.Sql(
                """
                UPDATE "Quizzes" 
                SET "PublicationStatus" = 1 
                WHERE "IsPublic" = true
                """);

            // Now drop the old IsPublic column
            migrationBuilder.DropColumn(
                name: "IsPublic",
                table: "Quizzes");

            migrationBuilder.CreateIndex(
                name: "IX_Quizzes_ReviewedById",
                table: "Quizzes",
                column: "ReviewedById");

            migrationBuilder.AddForeignKey(
                name: "FK_Quizzes_Users_ReviewedById",
                table: "Quizzes",
                column: "ReviewedById",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Quizzes_Users_ReviewedById",
                table: "Quizzes");

            migrationBuilder.DropIndex(
                name: "IX_Quizzes_ReviewedById",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "PublicationStatus",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "ReviewedById",
                table: "Quizzes");

            migrationBuilder.AddColumn<bool>(
                name: "IsPublic",
                table: "Quizzes",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}