using Entities.Enums;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DatabaseRepositories.Migrations
{
    /// <inheritdoc />
    public partial class AddQuestionTextFormat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:order_status", "RECEIVED,IN_PROGRESS,COMPLETED,FAILED")
                .Annotation("Npgsql:Enum:question_type", "TEXT_INPUT,SINGLE_CHOICE,MULTIPLE_CHOICE")
                .Annotation("Npgsql:Enum:step_status", "RECEIVED,IN_PROGRESS,COMPLETED,FAILED")
                .Annotation("Npgsql:Enum:text_format", "NONE,URL")
                .OldAnnotation("Npgsql:Enum:order_status", "RECEIVED,IN_PROGRESS,COMPLETED,FAILED")
                .OldAnnotation("Npgsql:Enum:question_type", "TEXT_INPUT,SINGLE_CHOICE,MULTIPLE_CHOICE")
                .OldAnnotation("Npgsql:Enum:step_status", "RECEIVED,IN_PROGRESS,COMPLETED,FAILED");

            migrationBuilder.AddColumn<TextFormat>(
                name: "text_format",
                table: "question",
                type: "text_format",
                nullable: false,
                defaultValue: TextFormat.None);

            // The seeder only inserts missing integration types, so existing databases
            // get the URL format on the 3PL endpoint questions here.
            migrationBuilder.Sql("""
                UPDATE question SET text_format = 'URL'
                WHERE id IN (
                    '55555555-0000-0000-0000-000000000005',
                    '55555555-0000-0000-0000-000000000006',
                    '55555555-0000-0000-0000-000000000008',
                    '55555555-0000-0000-0000-000000000010',
                    '55555555-0000-0000-0000-000000000013');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "text_format",
                table: "question");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:order_status", "RECEIVED,IN_PROGRESS,COMPLETED,FAILED")
                .Annotation("Npgsql:Enum:question_type", "TEXT_INPUT,SINGLE_CHOICE,MULTIPLE_CHOICE")
                .Annotation("Npgsql:Enum:step_status", "RECEIVED,IN_PROGRESS,COMPLETED,FAILED")
                .OldAnnotation("Npgsql:Enum:order_status", "RECEIVED,IN_PROGRESS,COMPLETED,FAILED")
                .OldAnnotation("Npgsql:Enum:question_type", "TEXT_INPUT,SINGLE_CHOICE,MULTIPLE_CHOICE")
                .OldAnnotation("Npgsql:Enum:step_status", "RECEIVED,IN_PROGRESS,COMPLETED,FAILED")
                .OldAnnotation("Npgsql:Enum:text_format", "NONE,URL");
        }
    }
}
