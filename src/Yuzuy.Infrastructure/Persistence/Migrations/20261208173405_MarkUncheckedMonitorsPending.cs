using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yuzuy.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MarkUncheckedMonitorsPending : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Monitors that were never checked showed as up; they are pending until their first result.
            migrationBuilder.Sql(
                "UPDATE [Monitors] SET [Status] = 'Pending' WHERE [IsPaused] = 0 AND [LastCheckedAtUtc] IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [Monitors] SET [Status] = 'Up' WHERE [Status] = 'Pending';");
        }
    }
}
