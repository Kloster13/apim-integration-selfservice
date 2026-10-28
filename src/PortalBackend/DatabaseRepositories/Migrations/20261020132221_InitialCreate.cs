using System;
using Entities.Enums;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DatabaseRepositories.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:order_status", "RECEIVED,IN_PROGRESS,COMPLETED,FAILED")
                .Annotation("Npgsql:Enum:question_type", "TEXT_INPUT,SINGLE_CHOICE,MULTIPLE_CHOICE")
                .Annotation("Npgsql:Enum:step_status", "RECEIVED,IN_PROGRESS,COMPLETED,FAILED");

            migrationBuilder.CreateTable(
                name: "integration_type",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_integration_type", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    integration_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<OrderStatus>(type: "order_status", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_orders", x => x.id);
                    table.ForeignKey(
                        name: "FK_orders_integration_type_integration_type_id",
                        column: x => x.integration_type_id,
                        principalTable: "integration_type",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "question",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    integration_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_order = table.Column<int>(type: "integer", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    question_type = table.Column<QuestionType>(type: "question_type", nullable: false),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    is_start = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_question", x => x.id);
                    table.ForeignKey(
                        name: "FK_question_integration_type_integration_type_id",
                        column: x => x.integration_type_id,
                        principalTable: "integration_type",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "order_answer",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_text = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<string>(type: "text", nullable: false),
                    environment = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_answer", x => x.id);
                    table.ForeignKey(
                        name: "FK_order_answer_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "order_step",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<StepStatus>(type: "step_status", nullable: false),
                    result = table.Column<string>(type: "text", nullable: true),
                    error_message = table.Column<string>(type: "text", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_step", x => x.id);
                    table.ForeignKey(
                        name: "FK_order_step_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "answer_option",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_answer_option", x => x.id);
                    table.ForeignKey(
                        name: "FK_answer_option_question_question_id",
                        column: x => x.question_id,
                        principalTable: "question",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "transition",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    when_option_id = table.Column<Guid>(type: "uuid", nullable: true),
                    to_question_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transition", x => x.id);
                    table.ForeignKey(
                        name: "FK_transition_answer_option_when_option_id",
                        column: x => x.when_option_id,
                        principalTable: "answer_option",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transition_question_from_question_id",
                        column: x => x.from_question_id,
                        principalTable: "question",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_transition_question_to_question_id",
                        column: x => x.to_question_id,
                        principalTable: "question",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_answer_option_question_id",
                table: "answer_option",
                column: "question_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_answer_order_id",
                table: "order_answer",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_step_order_id",
                table: "order_step",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "IX_orders_integration_type_id",
                table: "orders",
                column: "integration_type_id");

            migrationBuilder.CreateIndex(
                name: "ux_question_one_start_per_type",
                table: "question",
                column: "integration_type_id",
                unique: true,
                filter: "is_start");

            migrationBuilder.CreateIndex(
                name: "IX_transition_to_question_id",
                table: "transition",
                column: "to_question_id");

            migrationBuilder.CreateIndex(
                name: "IX_transition_when_option_id",
                table: "transition",
                column: "when_option_id");

            migrationBuilder.CreateIndex(
                name: "ux_transition_from_when",
                table: "transition",
                columns: new[] { "from_question_id", "when_option_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_answer");

            migrationBuilder.DropTable(
                name: "order_step");

            migrationBuilder.DropTable(
                name: "transition");

            migrationBuilder.DropTable(
                name: "orders");

            migrationBuilder.DropTable(
                name: "answer_option");

            migrationBuilder.DropTable(
                name: "question");

            migrationBuilder.DropTable(
                name: "integration_type");
        }
    }
}
