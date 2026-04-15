using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectKakel.Migrations
{
    /// <inheritdoc />
    public partial class AddKycDocument : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "KycDocumentPath",
                table: "AspNetUsers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "KycSubmitted",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "KycDocumentPath",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "KycSubmitted",
                table: "AspNetUsers");
        }
    }
}
