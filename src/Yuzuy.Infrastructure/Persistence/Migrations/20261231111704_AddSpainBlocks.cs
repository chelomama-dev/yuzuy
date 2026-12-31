using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yuzuy.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSpainBlocks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastSpainBlockAlertAtUtc",
                table: "Teams",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BlockedInSpainBy",
                table: "Monitors",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "BlockedInSpainSeenAtUtc",
                table: "Monitors",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastSpainBlockAlertAtUtc",
                table: "Teams");

            migrationBuilder.DropColumn(
                name: "BlockedInSpainBy",
                table: "Monitors");

            migrationBuilder.DropColumn(
                name: "BlockedInSpainSeenAtUtc",
                table: "Monitors");
        }
    }
}
