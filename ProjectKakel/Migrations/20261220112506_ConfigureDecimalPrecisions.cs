using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectKakel.Migrations
{
    /// <inheritdoc />
    public partial class ConfigureDecimalPrecisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "CollateralEthAmount",
                table: "LiquidationRequests",
                type: "decimal(28,18)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "CollateralEthAmount",
                table: "LiquidationRequests",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(28,18)");
        }
    }
}
