using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DatabaseRepositories.Migrations
{
    /// <inheritdoc />
    public partial class OrderStepJsonbAndStepOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Postgres cannot cast text to jsonb implicitly, so USING is required.
            migrationBuilder.Sql("ALTER TABLE order_step ALTER COLUMN result TYPE jsonb USING result::jsonb;");

            migrationBuilder.AddColumn<int>(
                name: "step_order",
                table: "order_step",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "step_order",
                table: "order_step");

            migrationBuilder.Sql("ALTER TABLE order_step ALTER COLUMN result TYPE text USING result::text;");
        }
    }
}
