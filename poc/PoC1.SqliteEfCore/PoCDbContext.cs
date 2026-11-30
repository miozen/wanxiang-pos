using Microsoft.EntityFrameworkCore;

namespace PoC1.SqliteEfCore;

public class PoCDbContext : DbContext
{
    public PoCDbContext(DbContextOptions<PoCDbContext> options) : base(options) { }

    public DbSet<SimGoods> Goods => Set<SimGoods>();
    public DbSet<SimMember> Members => Set<SimMember>();
    public DbSet<SimOrder> Orders => Set<SimOrder>();
    public DbSet<SimOrderDetail> OrderDetails => Set<SimOrderDetail>();
    public DbSet<SimRefundIdempotent> RefundIdempotents => Set<SimRefundIdempotent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var scale2 = new DecimalToFixedIntConverter(2);
        var scale3 = new DecimalToFixedIntConverter(3);

        modelBuilder.Entity<SimGoods>(b =>
        {
            b.ToTable("sim_goods", t => t.HasCheckConstraint("ck_sim_goods_stock_nonneg", "stock >= 0"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Barcode).HasMaxLength(64).IsRequired();
            b.HasIndex(x => x.Barcode).IsUnique();
            b.Property(x => x.Name).HasMaxLength(128).IsRequired();
            b.Property(x => x.SalePrice).HasColumnName("sale_price").HasColumnType("INTEGER").HasConversion(scale2);
            b.Property(x => x.Stock).HasColumnName("stock").HasColumnType("INTEGER").HasConversion(scale3);
        });

        modelBuilder.Entity<SimMember>(b =>
        {
            b.ToTable("sim_member", t => t.HasCheckConstraint("ck_sim_member_bal_nonneg", "balance >= 0"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            b.HasIndex(x => x.Phone).IsUnique();
            b.Property(x => x.Balance).HasColumnName("balance").HasColumnType("INTEGER").HasConversion(scale2);
        });

        modelBuilder.Entity<SimOrder>(b =>
        {
            b.ToTable("sim_order");
            b.HasKey(x => x.Id);
            b.Property(x => x.OrderNo).HasMaxLength(64).IsRequired();
            b.Property(x => x.RequestNo).HasMaxLength(64).IsRequired();
            b.HasIndex(x => x.OrderNo).IsUnique();
            b.HasIndex(x => x.RequestNo).IsUnique();
            b.Property(x => x.TotalAmount).HasColumnName("total_amount").HasColumnType("INTEGER").HasConversion(scale2);
            b.Property(x => x.PayAmount).HasColumnName("pay_amount").HasColumnType("INTEGER").HasConversion(scale2);
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.Property(x => x.Note).HasMaxLength(256);
            b.HasMany(x => x.Details).WithOne().HasForeignKey(d => d.OrderId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SimOrderDetail>(b =>
        {
            b.ToTable("sim_order_detail");
            b.HasKey(x => x.Id);
            b.Property(x => x.Quantity).HasColumnName("quantity").HasColumnType("INTEGER").HasConversion(scale3);
            b.Property(x => x.UnitPrice).HasColumnName("unit_price").HasColumnType("INTEGER").HasConversion(scale2);
            b.Property(x => x.LineTotal).HasColumnName("line_total").HasColumnType("INTEGER").HasConversion(scale2);
        });

        modelBuilder.Entity<SimRefundIdempotent>(b =>
        {
            b.ToTable("sim_refund_idempotent");
            b.HasKey(x => new { x.ReqId, x.BizType });
            b.Property(x => x.ReqId).HasMaxLength(64);
            b.Property(x => x.BizType).HasMaxLength(32);
            b.Property(x => x.OrderNo).HasMaxLength(64).IsRequired();
        });
    }
}
