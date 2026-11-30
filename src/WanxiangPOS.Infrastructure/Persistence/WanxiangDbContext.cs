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
    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<PrintConfig> PrintConfigs => Set<PrintConfig>();
    public DbSet<BrandConfig> BrandConfigs => Set<BrandConfig>();
    public DbSet<BusinessStrategy> BusinessStrategies => Set<BusinessStrategy>();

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

            entity.Property(x => x.LogoPath)
                .HasColumnName("logo_path")
                .HasMaxLength(256);

            entity.Property(x => x.IconPath)
                .HasColumnName("icon_path")
                .HasMaxLength(256);

            entity.Property(x => x.Remark)
                .HasColumnName("remark")
                .HasMaxLength(512);

            entity.Property(x => x.ContactPhone)
                .HasColumnName("contact_phone")
                .HasMaxLength(64);

            entity.Property(x => x.Address)
                .HasColumnName("address")
                .HasMaxLength(256);

            entity.Property(x => x.CreatedAtUtc)
                .HasColumnName("created_at_utc")
                .IsRequired();

            entity.Property(x => x.UpdatedAtUtc)
                .HasColumnName("updated_at_utc")
                .IsRequired();
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("app_user");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id)
                .HasColumnName("id")
                .ValueGeneratedOnAdd();

            entity.Property(x => x.Username)
                .HasColumnName("username")
                .HasMaxLength(64)
                .IsRequired();
            entity.HasIndex(x => x.Username)
                .IsUnique()
                .HasDatabaseName("uk_app_user_username");

            entity.Property(x => x.DisplayName)
                .HasColumnName("display_name")
                .HasMaxLength(64)
                .IsRequired();
            entity.Property(x => x.PasswordHash)
                .HasColumnName("password_hash")
                .HasMaxLength(256)
                .IsRequired();
            entity.Property(x => x.Enabled)
                .HasColumnName("enabled")
                .HasColumnType("INTEGER")
                .IsRequired();
            entity.Property(x => x.IsBuiltin)
                .HasColumnName("is_builtin")
                .HasColumnType("INTEGER")
                .IsRequired();
            entity.Property(x => x.MustChangePassword)
                .HasColumnName("must_change_password")
                .HasColumnType("INTEGER")
                .IsRequired();
            entity.Property(x => x.LastLoginAtUtc)
                .HasColumnName("last_login_at_utc");
            entity.Property(x => x.CreatedAtUtc)
                .HasColumnName("created_at_utc")
                .IsRequired();
            entity.Property(x => x.UpdatedAtUtc)
                .HasColumnName("updated_at_utc")
                .IsRequired();
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("role");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id)
                .HasColumnName("id")
                .ValueGeneratedOnAdd();

            entity.Property(x => x.RoleCode)
                .HasColumnName("role_code")
                .HasMaxLength(64)
                .IsRequired();
            entity.HasIndex(x => x.RoleCode)
                .IsUnique()
                .HasDatabaseName("uk_role_code");

            entity.Property(x => x.RoleName)
                .HasColumnName("role_name")
                .HasMaxLength(64)
                .IsRequired();
            entity.Property(x => x.Description)
                .HasColumnName("description")
                .HasMaxLength(256);
            entity.Property(x => x.IsBuiltin)
                .HasColumnName("is_builtin")
                .HasColumnType("INTEGER")
                .IsRequired();
            entity.Property(x => x.IsAdmin)
                .HasColumnName("is_admin")
                .HasColumnType("INTEGER")
                .IsRequired();
            entity.Property(x => x.Enabled)
                .HasColumnName("enabled")
                .HasColumnType("INTEGER")
                .IsRequired();
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.ToTable("user_role");
            entity.HasKey(x => new { x.UserId, x.RoleId });

            entity.Property(x => x.UserId)
                .HasColumnName("user_id")
                .ValueGeneratedNever();
            entity.Property(x => x.RoleId)
                .HasColumnName("role_id")
                .ValueGeneratedNever();

            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Role>()
                .WithMany()
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.ToTable("role_permission");
            entity.HasKey(x => new { x.RoleId, x.PermissionCode });

            entity.Property(x => x.RoleId)
                .HasColumnName("role_id")
                .ValueGeneratedNever();
            entity.Property(x => x.PermissionCode)
                .HasColumnName("permission_code")
                .HasMaxLength(64)
                .IsRequired()
                .ValueGeneratedNever();

            entity.HasOne<Role>()
                .WithMany()
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PrintConfig>(entity =>
        {
            entity.ToTable("print_config");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();

            entity.Property(x => x.Header)
                .HasColumnName("header")
                .HasMaxLength(128)
                .IsRequired();
            entity.Property(x => x.Phone)
                .HasColumnName("phone")
                .HasMaxLength(64);
            entity.Property(x => x.Address)
                .HasColumnName("address")
                .HasMaxLength(256);
            entity.Property(x => x.WelcomeText)
                .HasColumnName("welcome_text")
                .HasMaxLength(256);
            entity.Property(x => x.FooterText)
                .HasColumnName("footer_text")
                .HasMaxLength(256);
            entity.Property(x => x.AutoPrint)
                .HasColumnName("auto_print")
                .HasColumnType("INTEGER")
                .IsRequired();
            entity.Property(x => x.OpenCashDrawer)
                .HasColumnName("open_cash_drawer")
                .HasColumnType("INTEGER")
                .IsRequired();
            entity.Property(x => x.UpdatedAtUtc)
                .HasColumnName("updated_at_utc")
                .IsRequired();
        });

        modelBuilder.Entity<BrandConfig>(entity =>
        {
            entity.ToTable("brand_config");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id)
                .HasColumnName("id")
                .ValueGeneratedOnAdd();

            entity.Property(x => x.BrandCode)
                .HasColumnName("brand_code")
                .HasMaxLength(64)
                .IsRequired();
            entity.HasIndex(x => x.BrandCode)
                .IsUnique()
                .HasDatabaseName("uk_brand_config_code");

            entity.Property(x => x.BrandName)
                .HasColumnName("brand_name")
                .HasMaxLength(128)
                .IsRequired();
            entity.Property(x => x.CouponEnabled)
                .HasColumnName("coupon_enabled")
                .HasColumnType("INTEGER")
                .IsRequired();
            entity.Property(x => x.UpdatedAtUtc)
                .HasColumnName("updated_at_utc")
                .IsRequired();
        });

        modelBuilder.Entity<BusinessStrategy>(entity =>
        {
            entity.ToTable("business_strategy");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();

            entity.Property(x => x.LowStockAlertEnabled)
                .HasColumnName("low_stock_alert_enabled")
                .HasColumnType("INTEGER")
                .IsRequired();
            entity.Property(x => x.DailyBackupTime)
                .HasColumnName("daily_backup_time")
                .HasMaxLength(5)
                .IsRequired();
            entity.Property(x => x.SnapshotRefreshMinutes)
                .HasColumnName("snapshot_refresh_minutes")
                .IsRequired();
            entity.Property(x => x.CloudSyncEnabled)
                .HasColumnName("cloud_sync_enabled")
                .HasColumnType("INTEGER")
                .IsRequired();
            entity.Property(x => x.UpdatedAtUtc)
                .HasColumnName("updated_at_utc")
                .IsRequired();
        });
    }
}
