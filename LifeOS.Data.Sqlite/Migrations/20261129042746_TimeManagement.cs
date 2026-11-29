using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Data.Sqlite.Migrations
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
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsTravelTask",
                table: "StudyTasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "StartMinutes",
                table: "StudyTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EndMinutes",
                table: "ProjectTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsTravelTask",
                table: "ProjectTasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "StartMinutes",
                table: "ProjectTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EndMinutes",
                table: "PersonalTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsTravelTask",
                table: "PersonalTasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "StartMinutes",
                table: "PersonalTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EndMinutes",
                table: "JobTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsTravelTask",
                table: "JobTasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "StartMinutes",
                table: "JobTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Semesters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    StartDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Semesters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TravelBlocks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Title = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    DaysMask = table.Column<int>(type: "INTEGER", nullable: false),
                    StartMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    EndMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    OnlyOnClassDays = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TravelBlocks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClassSlots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SemesterId = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    ClassType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    DaysMask = table.Column<int>(type: "INTEGER", nullable: false),
                    StartMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    EndMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    Room = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Teacher = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    StudySubjectId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "INTEGER", nullable: false)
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
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ClassSlotId = table.Column<int>(type: "INTEGER", nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "INTEGER", nullable: false)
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
