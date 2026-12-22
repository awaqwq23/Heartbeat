using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Heartbeat.Server.Migrations
{
    /// <inheritdoc />
    public partial class AddMoodReflections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MoodReflections",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OwnerId = table.Column<string>(type: "text", nullable: false),
                    DeviceId = table.Column<long>(type: "bigint", nullable: false),
                    ReflectionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SlotHour = table.Column<short>(type: "smallint", nullable: false),
                    Summary = table.Column<string>(type: "text", nullable: false),
                    CandidateWordsJson = table.Column<string>(type: "jsonb", nullable: false),
                    CandidateThoughtsJson = table.Column<string>(type: "jsonb", nullable: false),
                    GeneratedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Model = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    SelectedWord = table.Column<string>(type: "text", nullable: true),
                    SelectedThought = table.Column<string>(type: "text", nullable: true),
                    SelectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MoodReflections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MoodReflections_Devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MoodReflections_DeviceId",
                table: "MoodReflections",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_MoodReflections_OwnerId_DeviceId_ReflectionDate_SlotHour",
                table: "MoodReflections",
                columns: new[] { "OwnerId", "DeviceId", "ReflectionDate", "SlotHour" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MoodReflections");
        }
    }
}
