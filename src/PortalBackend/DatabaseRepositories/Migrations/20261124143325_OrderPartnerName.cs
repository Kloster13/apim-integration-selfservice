using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DatabaseRepositories.Migrations
{
    /// <inheritdoc />
    public partial class OrderPartnerName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "partner_name",
                table: "orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "partner_name",
                table: "orders");
        }
    }
}
