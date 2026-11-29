using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.MVC.Migrations
{
    /// <inheritdoc />
    public partial class TimeManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EndMinutes",
                table: "StudyTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsTravelTask",
                table: "StudyTasks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "StartMinutes",
                table: "StudyTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EndMinutes",
                table: "ProjectTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsTravelTask",
                table: "ProjectTasks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "StartMinutes",
                table: "ProjectTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EndMinutes",
                table: "PersonalTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsTravelTask",
                table: "PersonalTasks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "StartMinutes",
                table: "PersonalTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EndMinutes",
                table: "JobTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsTravelTask",
                table: "JobTasks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "StartMinutes",
                table: "JobTasks",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Semesters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SyncId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Semesters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TravelBlocks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DaysMask = table.Column<int>(type: "int", nullable: false),
                    StartMinutes = table.Column<int>(type: "int", nullable: false),
                    EndMinutes = table.Column<int>(type: "int", nullable: false),
                    OnlyOnClassDays = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SyncId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TravelBlocks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClassSlots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SemesterId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ClassType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DaysMask = table.Column<int>(type: "int", nullable: false),
                    StartMinutes = table.Column<int>(type: "int", nullable: false),
                    EndMinutes = table.Column<int>(type: "int", nullable: false),
                    Room = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Teacher = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    StudySubjectId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SyncId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassSlots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassSlots_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClassSlots_StudySubjects_StudySubjectId",
                        column: x => x.StudySubjectId,
                        principalTable: "StudySubjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ClassOffs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ClassSlotId = table.Column<int>(type: "int", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SyncId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassOffs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassOffs_ClassSlots_ClassSlotId",
                        column: x => x.ClassSlotId,
                        principalTable: "ClassSlots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClassOffs_ClassSlotId",
                table: "ClassOffs",
                column: "ClassSlotId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassOffs_Date",
                table: "ClassOffs",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_ClassOffs_SyncId",
                table: "ClassOffs",
                column: "SyncId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassSlots_SemesterId",
                table: "ClassSlots",
                column: "SemesterId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassSlots_StudySubjectId",
                table: "ClassSlots",
                column: "StudySubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassSlots_SyncId",
                table: "ClassSlots",
                column: "SyncId");

            migrationBuilder.CreateIndex(
                name: "IX_Semesters_SyncId",
                table: "Semesters",
                column: "SyncId");

            migrationBuilder.CreateIndex(
                name: "IX_TravelBlocks_SyncId",
                table: "TravelBlocks",
                column: "SyncId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClassOffs");

            migrationBuilder.DropTable(
                name: "TravelBlocks");

            migrationBuilder.DropTable(
                name: "ClassSlots");

            migrationBuilder.DropTable(
                name: "Semesters");

            migrationBuilder.DropColumn(
                name: "EndMinutes",
                table: "StudyTasks");

            migrationBuilder.DropColumn(
                name: "IsTravelTask",
                table: "StudyTasks");

            migrationBuilder.DropColumn(
                name: "StartMinutes",
                table: "StudyTasks");

            migrationBuilder.DropColumn(
                name: "EndMinutes",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "IsTravelTask",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "StartMinutes",
                table: "ProjectTasks");

            migrationBuilder.DropColumn(
                name: "EndMinutes",
                table: "PersonalTasks");

            migrationBuilder.DropColumn(
                name: "IsTravelTask",
                table: "PersonalTasks");

            migrationBuilder.DropColumn(
                name: "StartMinutes",
                table: "PersonalTasks");

            migrationBuilder.DropColumn(
                name: "EndMinutes",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "IsTravelTask",
                table: "JobTasks");

            migrationBuilder.DropColumn(
                name: "StartMinutes",
                table: "JobTasks");
        }
    }
}
