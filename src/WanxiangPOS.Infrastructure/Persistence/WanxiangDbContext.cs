using Microsoft.EntityFrameworkCore;
using WanxiangPOS.Domain.Shared;
using WanxiangPOS.Domain.System;

namespace WanxiangPOS.Infrastructure.Persistence;

/// <summary>
/// 万象收银系统主持久化上下文（仅限 Infrastructure 内部使用）。
/// </summary>
public sealed class WanxiangDbContext : DbContext
{
    public DbSet<StoreProfile> StoreProfiles => Set<StoreProfile>();

    public WanxiangDbContext(DbContextOptions<WanxiangDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var moneyConverter = new DecimalToFixedIntConverter(PosMath.MoneyScale);
        var qtyConverter = new DecimalToFixedIntConverter(PosMath.QuantityScale);

        modelBuilder.Entity<StoreProfile>(entity =>
        {
            entity.ToTable("store_profile", table =>
            {
                table.HasCheckConstraint("ck_store_profile_cash_nonneg", "cash_float_amount >= 0");
                table.HasCheckConstraint("ck_store_profile_threshold_nonneg", "default_low_stock_threshold >= 0");
            });

            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id)
                .HasColumnName("id")
                .ValueGeneratedOnAdd();

            entity.Property(x => x.StoreCode)
                .HasColumnName("store_code")
                .HasMaxLength(64)
                .IsRequired();

            entity.HasIndex(x => x.StoreCode)
                .IsUnique()
                .HasDatabaseName("uk_store_profile_code");

            entity.Property(x => x.StoreName)
                .HasColumnName("store_name")
                .HasMaxLength(128)
                .IsRequired();

            entity.Property(x => x.CashFloatAmount)
                .HasColumnName("cash_float_amount")
                .HasColumnType("INTEGER")
                .HasConversion(moneyConverter)
                .IsRequired();

            entity.Property(x => x.DefaultLowStockThreshold)
                .HasColumnName("default_low_stock_threshold")
                .HasColumnType("INTEGER")
                .HasConversion(qtyConverter)
                .IsRequired();

            entity.Property(x => x.CreatedAtUtc)
                .HasColumnName("created_at_utc")
                .IsRequired();

            entity.Property(x => x.UpdatedAtUtc)
                .HasColumnName("updated_at_utc")
                .IsRequired();
        });
    }
}
