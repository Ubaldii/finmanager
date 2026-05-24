using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialManagement.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceStopLossTakeProfitWithExitFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "TakeProfit",
                table: "Trades",
                newName: "ExitQuantity");

            migrationBuilder.RenameColumn(
                name: "StopLoss",
                table: "Trades",
                newName: "ExitCapital");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ExitQuantity",
                table: "Trades",
                newName: "TakeProfit");

            migrationBuilder.RenameColumn(
                name: "ExitCapital",
                table: "Trades",
                newName: "StopLoss");
        }
    }
}
