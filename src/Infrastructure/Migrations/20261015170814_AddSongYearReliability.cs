using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSongYearReliability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsYearReliable",
                table: "Songs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "YearCheckedOnUtc",
                table: "Songs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Songs_YearCheckedOnUtc",
                table: "Songs",
                column: "YearCheckedOnUtc");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_ExpiresOnUtc",
                table: "RefreshTokens",
                column: "ExpiresOnUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Songs_YearCheckedOnUtc",
                table: "Songs");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_ExpiresOnUtc",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "IsYearReliable",
                table: "Songs");

            migrationBuilder.DropColumn(
                name: "YearCheckedOnUtc",
                table: "Songs");
        }
    }
}
