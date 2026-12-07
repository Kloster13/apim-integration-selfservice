using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DatabaseRepositories.Migrations
{
    /// <inheritdoc />
    public partial class OrderStepErrorCodeAndUserMessage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "error_message",
                table: "order_step",
                newName: "user_message");

            migrationBuilder.AddColumn<string>(
                name: "error_code",
                table: "order_step",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "error_code",
                table: "order_step");

            migrationBuilder.RenameColumn(
                name: "user_message",
                table: "order_step",
                newName: "error_message");
        }
    }
}
