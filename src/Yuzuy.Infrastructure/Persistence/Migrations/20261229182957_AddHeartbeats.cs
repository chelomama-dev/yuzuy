using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yuzuy.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHeartbeats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EncryptedPingToken",
                table: "Monitors",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GraceSeconds",
                table: "Monitors",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "Monitors",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Http");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastPingAtUtc",
                table: "Monitors",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastSignalStatus",
                table: "Monitors",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "PingTokenHash",
                table: "Monitors",
                type: "binary(32)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Monitors_PingTokenHash",
                table: "Monitors",
                column: "PingTokenHash",
                unique: true,
                filter: "[PingTokenHash] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Monitors_PingTokenHash",
                table: "Monitors");

            migrationBuilder.DropColumn(
                name: "EncryptedPingToken",
                table: "Monitors");

            migrationBuilder.DropColumn(
                name: "GraceSeconds",
                table: "Monitors");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Monitors");

            migrationBuilder.DropColumn(
                name: "LastPingAtUtc",
                table: "Monitors");

            migrationBuilder.DropColumn(
                name: "LastSignalStatus",
                table: "Monitors");

            migrationBuilder.DropColumn(
                name: "PingTokenHash",
                table: "Monitors");
        }
    }
}
