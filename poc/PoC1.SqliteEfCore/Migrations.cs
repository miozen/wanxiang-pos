using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PoC1.SqliteEfCore.Migrations;

[DbContext(typeof(PoCDbContext))]
[Migration("20261130090001_InitialCreate")]
public sealed class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "sim_goods",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Barcode = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                sale_price = table.Column<long>(type: "INTEGER", nullable: false),
                stock = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sim_goods", x => x.Id);
                table.CheckConstraint("ck_sim_goods_stock_nonneg", "stock >= 0");
            });

        migrationBuilder.CreateTable(
            name: "sim_member",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Phone = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                balance = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sim_member", x => x.Id);
                table.CheckConstraint("ck_sim_member_bal_nonneg", "balance >= 0");
            });

        migrationBuilder.CreateTable(
            name: "sim_order",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                OrderNo = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                RequestNo = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                MemberId = table.Column<long>(type: "INTEGER", nullable: true),
                total_amount = table.Column<long>(type: "INTEGER", nullable: false),
                pay_amount = table.Column<long>(type: "INTEGER", nullable: false),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sim_order", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "sim_refund_idempotent",
            columns: table => new
            {
                ReqId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                BizType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                OrderNo = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sim_refund_idempotent", x => new { x.ReqId, x.BizType });
            });

        migrationBuilder.CreateTable(
            name: "sim_order_detail",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                OrderId = table.Column<long>(type: "INTEGER", nullable: false),
                GoodsId = table.Column<long>(type: "INTEGER", nullable: false),
                quantity = table.Column<long>(type: "INTEGER", nullable: false),
                unit_price = table.Column<long>(type: "INTEGER", nullable: false),
                line_total = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sim_order_detail", x => x.Id);
                table.ForeignKey(
                    name: "FK_sim_order_detail_sim_order_OrderId",
                    column: x => x.OrderId,
                    principalTable: "sim_order",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(name: "IX_sim_goods_Barcode", table: "sim_goods", column: "Barcode", unique: true);
        migrationBuilder.CreateIndex(name: "IX_sim_member_Phone", table: "sim_member", column: "Phone", unique: true);
        migrationBuilder.CreateIndex(name: "IX_sim_order_OrderNo", table: "sim_order", column: "OrderNo", unique: true);
        migrationBuilder.CreateIndex(name: "IX_sim_order_RequestNo", table: "sim_order", column: "RequestNo", unique: true);
        migrationBuilder.CreateIndex(name: "IX_sim_order_detail_OrderId", table: "sim_order_detail", column: "OrderId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "sim_order_detail");
        migrationBuilder.DropTable(name: "sim_refund_idempotent");
        migrationBuilder.DropTable(name: "sim_order");
        migrationBuilder.DropTable(name: "sim_member");
        migrationBuilder.DropTable(name: "sim_goods");
    }
}

[DbContext(typeof(PoCDbContext))]
[Migration("20261130090002_AddOrderNoteAndIndex")]
public sealed class AddOrderNoteAndIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Note",
            table: "sim_order",
            type: "TEXT",
            maxLength: 256,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_sim_order_Status",
            table: "sim_order",
            column: "Status");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_sim_order_Status", table: "sim_order");
        migrationBuilder.DropColumn(name: "Note", table: "sim_order");
    }
}

/// <summary>
/// 专门用于验证迁移失败回滚保护的独立 DbContext 与故障迁移。
/// </summary>
public sealed class FailingMigrationDbContext : PoCDbContext
{
    public FailingMigrationDbContext(DbContextOptions<PoCDbContext> options) : base(options) { }
}

[DbContext(typeof(FailingMigrationDbContext))]
[Migration("20261130090003_BrokenUpgrade")]
public sealed class BrokenUpgrade : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // 第一步 DDL 成功执行，第二步故意失败，验证 SQLite 事务化迁移整体回滚
        migrationBuilder.AddColumn<string>(
            name: "TempColBeforeFailure",
            table: "sim_order",
            type: "TEXT",
            nullable: true);

        migrationBuilder.Sql("INSERT INTO non_existent_table_xyz VALUES (1);");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "TempColBeforeFailure", table: "sim_order");
    }
}
