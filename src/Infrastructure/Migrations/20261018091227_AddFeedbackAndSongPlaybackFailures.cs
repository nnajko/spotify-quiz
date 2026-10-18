using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFeedbackAndSongPlaybackFailures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeviceKind",
                table: "ContactMessages",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "ContactMessages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PagePath",
                table: "ContactMessages",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Rating",
                table: "ContactMessages",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SongPlaybackFailures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SongId = table.Column<Guid>(type: "uuid", nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    ErrorType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PreviewHost = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Count = table.Column<int>(type: "integer", nullable: false),
                    LastFailedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SongPlaybackFailures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SongPlaybackFailures_Songs_SongId",
                        column: x => x.SongId,
                        principalTable: "Songs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SongPlaybackFailures_Day",
                table: "SongPlaybackFailures",
                column: "Day");

            migrationBuilder.CreateIndex(
                name: "IX_SongPlaybackFailures_LastFailedAt",
                table: "SongPlaybackFailures",
                column: "LastFailedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SongPlaybackFailures_SongId_Day_ErrorType_Source",
                table: "SongPlaybackFailures",
                columns: new[] { "SongId", "Day", "ErrorType", "Source" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SongPlaybackFailures");

            migrationBuilder.DropColumn(
                name: "DeviceKind",
                table: "ContactMessages");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "ContactMessages");

            migrationBuilder.DropColumn(
                name: "PagePath",
                table: "ContactMessages");

            migrationBuilder.DropColumn(
                name: "Rating",
                table: "ContactMessages");
        }
    }
}
