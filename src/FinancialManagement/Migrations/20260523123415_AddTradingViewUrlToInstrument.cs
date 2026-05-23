using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialManagement.Migrations
{
    /// <inheritdoc />
    public partial class AddTradingViewUrlToInstrument : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TradingViewUrl",
                table: "Instruments",
                type: "TEXT",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TradingViewUrl",
                table: "Instruments");
        }
    }
}
