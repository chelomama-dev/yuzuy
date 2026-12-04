using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yuzuy.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RaiseIntervalsToFreePlanMinimum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ADR 0006: five minutes is the free-plan minimum interval.
            migrationBuilder.Sql("UPDATE [Monitors] SET [IntervalSeconds] = 300 WHERE [IntervalSeconds] < 300;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The previous intervals are not kept, so there is nothing to restore.
        }
    }
}
