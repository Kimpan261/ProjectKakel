using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectKakel.Migrations
{
    /// <inheritdoc />
    public partial class AddRefreshTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE Transactions SET Type = '0' WHERE Type = 'Credit'");
            migrationBuilder.Sql("UPDATE Transactions SET Type = '1' WHERE Type = 'Debit'");

            migrationBuilder.AlterColumn<int>(
                name: "Type",
                table: "Transactions",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(10)",
                oldMaxLength: 10);

            migrationBuilder.AddColumn<string>(
                name: "RefreshToken",
                table: "AspNetUsers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RefreshTokenExpiryTime",
                table: "AspNetUsers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Project_AreaID",
                table: "Project",
                column: "AreaID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_AttachmentID",
                table: "Project",
                column: "AttachmentID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_CompanyID",
                table: "Project",
                column: "CompanyID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_FinancialsID",
                table: "Project",
                column: "FinancialsID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_InterestID",
                table: "Project",
                column: "InterestID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_LoanInformationID",
                table: "Project",
                column: "LoanInformationID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_RiskID",
                table: "Project",
                column: "RiskID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_SecuritiesID",
                table: "Project",
                column: "SecuritiesID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_TermsOfConditionID",
                table: "Project",
                column: "TermsOfConditionID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_TrancheID",
                table: "Project",
                column: "TrancheID");

            migrationBuilder.AddForeignKey(
                name: "FK_Project_Area_AreaID",
                table: "Project",
                column: "AreaID",
                principalTable: "Area",
                principalColumn: "AreaID");

            migrationBuilder.AddForeignKey(
                name: "FK_Project_Attachments_AttachmentID",
                table: "Project",
                column: "AttachmentID",
                principalTable: "Attachments",
                principalColumn: "AttachmentID");

            migrationBuilder.AddForeignKey(
                name: "FK_Project_Company_CompanyID",
                table: "Project",
                column: "CompanyID",
                principalTable: "Company",
                principalColumn: "CompanyID");

            migrationBuilder.AddForeignKey(
                name: "FK_Project_Financials_FinancialsID",
                table: "Project",
                column: "FinancialsID",
                principalTable: "Financials",
                principalColumn: "FinancialsID");

            migrationBuilder.AddForeignKey(
                name: "FK_Project_Interest_InterestID",
                table: "Project",
                column: "InterestID",
                principalTable: "Interest",
                principalColumn: "InterestID");

            migrationBuilder.AddForeignKey(
                name: "FK_Project_LoanInformation_LoanInformationID",
                table: "Project",
                column: "LoanInformationID",
                principalTable: "LoanInformation",
                principalColumn: "LoanInformationID");

            migrationBuilder.AddForeignKey(
                name: "FK_Project_Risk_RiskID",
                table: "Project",
                column: "RiskID",
                principalTable: "Risk",
                principalColumn: "RiskID");

            migrationBuilder.AddForeignKey(
                name: "FK_Project_Securities_SecuritiesID",
                table: "Project",
                column: "SecuritiesID",
                principalTable: "Securities",
                principalColumn: "SecuritiesID");

            migrationBuilder.AddForeignKey(
                name: "FK_Project_TermsOfCondition_TermsOfConditionID",
                table: "Project",
                column: "TermsOfConditionID",
                principalTable: "TermsOfCondition",
                principalColumn: "TermsOfConditionID");

            migrationBuilder.AddForeignKey(
                name: "FK_Project_Tranche_TrancheID",
                table: "Project",
                column: "TrancheID",
                principalTable: "Tranche",
                principalColumn: "TrancheID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Project_Area_AreaID",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_Attachments_AttachmentID",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_Company_CompanyID",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_Financials_FinancialsID",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_Interest_InterestID",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_LoanInformation_LoanInformationID",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_Risk_RiskID",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_Securities_SecuritiesID",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_TermsOfCondition_TermsOfConditionID",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_Tranche_TrancheID",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_AreaID",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_AttachmentID",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_CompanyID",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_FinancialsID",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_InterestID",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_LoanInformationID",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_RiskID",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_SecuritiesID",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_TermsOfConditionID",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_TrancheID",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "RefreshToken",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "RefreshTokenExpiryTime",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                table: "Transactions",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");
        }
    }
}
