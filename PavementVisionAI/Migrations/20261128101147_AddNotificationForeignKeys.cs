using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PavementVisionAI.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationForeignKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PavementAssessmentId",
                table: "Notifications",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RoadId",
                table: "Notifications",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RoadImageId",
                table: "Notifications",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_PavementAssessmentId",
                table: "Notifications",
                column: "PavementAssessmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RoadId",
                table: "Notifications",
                column: "RoadId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RoadImageId",
                table: "Notifications",
                column: "RoadImageId");

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_PavementAssessments_PavementAssessmentId",
                table: "Notifications",
                column: "PavementAssessmentId",
                principalTable: "PavementAssessments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_RoadImages_RoadImageId",
                table: "Notifications",
                column: "RoadImageId",
                principalTable: "RoadImages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Roads_RoadId",
                table: "Notifications",
                column: "RoadId",
                principalTable: "Roads",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Backfill foreign keys for existing notifications safely without deleting records
            migrationBuilder.Sql("""
                UPDATE n
                SET n.PavementAssessmentId = a.Id,
                    n.RoadId = a.RoadId,
                    n.RoadImageId = a.RoadImageId
                FROM Notifications n
                INNER JOIN PavementAssessments a ON n.RelatedEntityId = a.Id
                WHERE n.RelatedEntityType = 'PavementAssessment'
                  AND n.PavementAssessmentId IS NULL;

                UPDATE n
                SET n.RoadImageId = img.Id,
                    n.RoadId = img.RoadId
                FROM Notifications n
                INNER JOIN RoadImages img ON n.RelatedEntityId = img.Id
                WHERE n.RelatedEntityType = 'RoadImage'
                  AND n.RoadImageId IS NULL;

                UPDATE n
                SET n.RoadId = r.Id
                FROM Notifications n
                INNER JOIN Roads r ON n.RelatedEntityId = r.Id
                WHERE n.RelatedEntityType = 'Road'
                  AND n.RoadId IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_PavementAssessments_PavementAssessmentId",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_RoadImages_RoadImageId",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Roads_RoadId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_PavementAssessmentId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_RoadId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_RoadImageId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "PavementAssessmentId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "RoadId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "RoadImageId",
                table: "Notifications");
        }
    }
}
