using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yuzuy.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRetentionIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_MonitorHourlyStats_BucketStartUtc",
                table: "MonitorHourlyStats",
                column: "BucketStartUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Incidents_ResolvedAtUtc_WithFailure",
                table: "Incidents",
                column: "ResolvedAtUtc",
                filter: "[FailureCapturedAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Incidents_ResolvedAtUtc_WithLastOk",
                table: "Incidents",
                column: "ResolvedAtUtc",
                filter: "[LastOkCapturedAtUtc] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MonitorHourlyStats_BucketStartUtc",
                table: "MonitorHourlyStats");

            migrationBuilder.DropIndex(
                name: "IX_Incidents_ResolvedAtUtc_WithFailure",
                table: "Incidents");

            migrationBuilder.DropIndex(
                name: "IX_Incidents_ResolvedAtUtc_WithLastOk",
                table: "Incidents");
        }
    }
}
