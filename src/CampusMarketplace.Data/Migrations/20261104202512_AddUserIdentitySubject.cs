using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusMarketplace.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserIdentitySubject : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdentitySubject",
                table: "Users",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Users_IdentitySubject",
                table: "Users",
                column: "IdentitySubject",
                unique: true,
                filter: "[IdentitySubject] <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_IdentitySubject",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "IdentitySubject",
                table: "Users");
        }
    }
}
