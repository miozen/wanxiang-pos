using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WanxiangPOS.Application.Abstractions;
using WanxiangPOS.Domain.Goods;
using WanxiangPOS.Domain.Inventory;
using WanxiangPOS.Domain.Members;
using WanxiangPOS.Domain.Shared;
using WanxiangPOS.Domain.System;

namespace WanxiangPOS.Infrastructure.Persistence;

public sealed class EfPersistenceSessionFactory : IPersistenceSessionFactory
{
    private readonly IDbContextFactory<WanxiangDbContext> _dbContextFactory;

    public EfPersistenceSessionFactory(IDbContextFactory<WanxiangDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task<IPersistenceSession> CreateSessionAsync(CancellationToken ct = default)
    {
        var dbContext = await _dbContextFactory.CreateDbContextAsync(ct);
        return new EfPersistenceSession(dbContext);
    }
}

internal sealed class EfPersistenceSession : IPersistenceSession
{
    private readonly WanxiangDbContext _dbContext;
    private IDbContextTransaction? _transaction;

    public EfPersistenceSession(WanxiangDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task BeginTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
        {
            return;
        }

        _transaction = await _dbContext.Database.BeginTransactionAsync(ct);
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
        {
            await _transaction.CommitAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
        {
            await _transaction.RollbackAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
        => _dbContext.SaveChangesAsync(ct);

    public Task<StoreProfile?> GetPrimaryStoreProfileAsync(CancellationToken ct = default)
        => _dbContext.StoreProfiles.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);

    public async Task AddStoreProfileAsync(StoreProfile profile, CancellationToken ct = default)
        => await _dbContext.StoreProfiles.AddAsync(profile, ct);

    public Task<int> AdjustCashFloatAtomicallyAsync(long storeId, decimal delta, CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        return _dbContext.StoreProfiles
            .Where(x => x.Id == storeId && x.CashFloatAmount + delta >= 0m)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.CashFloatAmount, x => x.CashFloatAmount + delta)
                .SetProperty(x => x.UpdatedAtUtc, nowUtc), ct);
    }

    public Task<AppUser?> FindUserByUsernameAsync(string username, CancellationToken ct = default)
        => _dbContext.AppUsers.FirstOrDefaultAsync(x => x.Username == username.ToLowerInvariant(), ct);

    public Task<AppUser?> FindUserByIdAsync(long userId, CancellationToken ct = default)
        => _dbContext.AppUsers.FirstOrDefaultAsync(x => x.Id == userId, ct);

    public Task<List<AppUser>> ListUsersAsync(CancellationToken ct = default)
        => _dbContext.AppUsers.AsNoTracking().OrderBy(x => x.Username).ToListAsync(ct);

    public async Task AddUserAsync(AppUser user, CancellationToken ct = default)
        => await _dbContext.AppUsers.AddAsync(user, ct);

    public Task RemoveUserAsync(AppUser user, CancellationToken ct = default)
    {
        _dbContext.AppUsers.Remove(user);
        return Task.CompletedTask;
    }

    public Task<Role?> FindRoleByIdAsync(long roleId, CancellationToken ct = default)
        => _dbContext.Roles.FirstOrDefaultAsync(x => x.Id == roleId, ct);

    public Task<Role?> FindRoleByCodeAsync(string roleCode, CancellationToken ct = default)
        => _dbContext.Roles.FirstOrDefaultAsync(x => x.RoleCode == roleCode.Trim().ToUpperInvariant(), ct);

    public Task<List<Role>> ListRolesAsync(CancellationToken ct = default)
        => _dbContext.Roles.AsNoTracking().OrderBy(x => x.RoleCode).ToListAsync(ct);

    public async Task AddRoleAsync(Role role, CancellationToken ct = default)
        => await _dbContext.Roles.AddAsync(role, ct);

    public Task RemoveRoleAsync(Role role, CancellationToken ct = default)
    {
        _dbContext.Roles.Remove(role);
        return Task.CompletedTask;
    }

    public Task<List<UserRole>> ListUserRolesAsync(CancellationToken ct = default)
        => _dbContext.UserRoles.AsNoTracking().ToListAsync(ct);

    public Task<List<UserRole>> ListUserRolesByUserAsync(long userId, CancellationToken ct = default)
        => _dbContext.UserRoles.AsNoTracking().Where(x => x.UserId == userId).ToListAsync(ct);

    public Task<List<UserRole>> ListUserRolesByRoleAsync(long roleId, CancellationToken ct = default)
        => _dbContext.UserRoles.AsNoTracking().Where(x => x.RoleId == roleId).ToListAsync(ct);

    public async Task AddUserRoleAsync(UserRole userRole, CancellationToken ct = default)
        => await _dbContext.UserRoles.AddAsync(userRole, ct);

    public Task RemoveUserRoleAsync(UserRole userRole, CancellationToken ct = default)
    {
        _dbContext.UserRoles.Remove(userRole);
        return Task.CompletedTask;
    }

    public Task<List<RolePermission>> ListRolePermissionsAsync(CancellationToken ct = default)
        => _dbContext.RolePermissions.AsNoTracking().ToListAsync(ct);

    public Task<List<RolePermission>> ListRolePermissionsByRoleAsync(long roleId, CancellationToken ct = default)
        => _dbContext.RolePermissions.AsNoTracking().Where(x => x.RoleId == roleId).ToListAsync(ct);

    public async Task AddRolePermissionAsync(RolePermission rolePermission, CancellationToken ct = default)
        => await _dbContext.RolePermissions.AddAsync(rolePermission, ct);

    public Task RemoveRolePermissionAsync(RolePermission rolePermission, CancellationToken ct = default)
    {
        _dbContext.RolePermissions.Remove(rolePermission);
        return Task.CompletedTask;
    }

    public Task<PrintConfig?> GetPrintConfigAsync(CancellationToken ct = default)
        => _dbContext.PrintConfigs.FirstOrDefaultAsync(x => x.Id == PrintConfig.SingletonId, ct);

    public async Task AddPrintConfigAsync(PrintConfig config, CancellationToken ct = default)
        => await _dbContext.PrintConfigs.AddAsync(config, ct);

    public Task<BusinessStrategy?> GetBusinessStrategyAsync(CancellationToken ct = default)
        => _dbContext.BusinessStrategies.FirstOrDefaultAsync(x => x.Id == BusinessStrategy.SingletonId, ct);

    public async Task AddBusinessStrategyAsync(BusinessStrategy strategy, CancellationToken ct = default)
        => await _dbContext.BusinessStrategies.AddAsync(strategy, ct);

    public Task<List<BrandConfig>> ListBrandConfigsAsync(CancellationToken ct = default)
        => _dbContext.BrandConfigs.AsNoTracking().OrderBy(x => x.BrandCode).ToListAsync(ct);

    public Task<BrandConfig?> FindBrandConfigByCodeAsync(string brandCode, CancellationToken ct = default)
        => _dbContext.BrandConfigs.FirstOrDefaultAsync(x => x.BrandCode == brandCode.Trim().ToUpperInvariant(), ct);

    public async Task AddBrandConfigAsync(BrandConfig config, CancellationToken ct = default)
        => await _dbContext.BrandConfigs.AddAsync(config, ct);

    public Task RemoveBrandConfigAsync(BrandConfig config, CancellationToken ct = default)
    {
        _dbContext.BrandConfigs.Remove(config);
        return Task.CompletedTask;
    }

    // ---- P2.2 商品资料域 ----

    public Task<List<ProductBrand>> ListProductBrandsAsync(CancellationToken ct = default)
        => _dbContext.ProductBrands.AsNoTracking().OrderBy(x => x.Name).ToListAsync(ct);

    public Task<ProductBrand?> FindProductBrandByIdAsync(long id, CancellationToken ct = default)
        => _dbContext.ProductBrands.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<ProductBrand?> FindProductBrandByNameAsync(string name, CancellationToken ct = default)
        => _dbContext.ProductBrands.FirstOrDefaultAsync(x => x.Name == name.Trim(), ct);

    public async Task AddProductBrandAsync(ProductBrand brand, CancellationToken ct = default)
        => await _dbContext.ProductBrands.AddAsync(brand, ct);

    public Task RemoveProductBrandAsync(ProductBrand brand, CancellationToken ct = default)
    {
        _dbContext.ProductBrands.Remove(brand);
        return Task.CompletedTask;
    }

    public Task<List<ProductCategory>> ListProductCategoriesAsync(CancellationToken ct = default)
        => _dbContext.ProductCategories.AsNoTracking().OrderBy(x => x.ParentId).ThenBy(x => x.Name).ToListAsync(ct);

    public Task<ProductCategory?> FindProductCategoryByIdAsync(long id, CancellationToken ct = default)
        => _dbContext.ProductCategories.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task AddProductCategoryAsync(ProductCategory category, CancellationToken ct = default)
        => await _dbContext.ProductCategories.AddAsync(category, ct);

    public Task RemoveProductCategoryAsync(ProductCategory category, CancellationToken ct = default)
    {
        _dbContext.ProductCategories.Remove(category);
        return Task.CompletedTask;
    }

    public Task<List<Product>> ListProductsAsync(CancellationToken ct = default)
        => _dbContext.Products.AsNoTracking().OrderBy(x => x.Barcode).ToListAsync(ct);

    public Task<Product?> FindProductByIdAsync(long id, CancellationToken ct = default)
        => _dbContext.Products.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<Product?> FindProductByBarcodeAsync(string barcode, CancellationToken ct = default)
        => _dbContext.Products.FirstOrDefaultAsync(x => x.Barcode == barcode.Trim(), ct);

    public async Task AddProductAsync(Product product, CancellationToken ct = default)
        => await _dbContext.Products.AddAsync(product, ct);

    public Task RemoveProductAsync(Product product, CancellationToken ct = default)
    {
        _dbContext.Products.Remove(product);
        return Task.CompletedTask;
    }

    public Task<List<ProductCombo>> ListProductCombosAsync(CancellationToken ct = default)
        => _dbContext.ProductCombos.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public Task<List<ProductCombo>> ListCombosByGoodsIdAsync(long comboGoodsId, CancellationToken ct = default)
        => _dbContext.ProductCombos.AsNoTracking().Where(x => x.ComboGoodsId == comboGoodsId).OrderBy(x => x.SubGoodsId).ToListAsync(ct);

    public async Task AddProductComboAsync(ProductCombo combo, CancellationToken ct = default)
        => await _dbContext.ProductCombos.AddAsync(combo, ct);

    public Task RemoveProductComboAsync(ProductCombo combo, CancellationToken ct = default)
    {
        _dbContext.ProductCombos.Remove(combo);
        return Task.CompletedTask;
    }

    public Task<List<SkuLevelPrice>> ListSkuLevelPricesAsync(CancellationToken ct = default)
        => _dbContext.SkuLevelPrices.AsNoTracking().OrderBy(x => x.SkuId).ThenBy(x => x.LevelCode).ToListAsync(ct);

    public Task<List<SkuLevelPrice>> ListLevelPricesBySkuAsync(long skuId, CancellationToken ct = default)
        => _dbContext.SkuLevelPrices.AsNoTracking().Where(x => x.SkuId == skuId).OrderBy(x => x.LevelCode).ToListAsync(ct);

    public Task<SkuLevelPrice?> FindLevelPriceAsync(long skuId, string levelCode, CancellationToken ct = default)
        => _dbContext.SkuLevelPrices.FirstOrDefaultAsync(x => x.SkuId == skuId && x.LevelCode == levelCode.Trim().ToUpperInvariant(), ct);

    public async Task AddLevelPriceAsync(SkuLevelPrice price, CancellationToken ct = default)
        => await _dbContext.SkuLevelPrices.AddAsync(price, ct);

    public Task RemoveLevelPriceAsync(SkuLevelPrice price, CancellationToken ct = default)
    {
        _dbContext.SkuLevelPrices.Remove(price);
        return Task.CompletedTask;
    }

    public Task<List<MemberLevel>> ListMemberLevelsAsync(CancellationToken ct = default)
        => _dbContext.MemberLevels.AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.LevelCode).ToListAsync(ct);

    public Task<MemberLevel?> FindMemberLevelByCodeAsync(string levelCode, CancellationToken ct = default)
        => _dbContext.MemberLevels.FirstOrDefaultAsync(x => x.LevelCode == levelCode.Trim().ToUpperInvariant(), ct);

    public Task<MemberLevel?> FindMemberLevelByIdAsync(long id, CancellationToken ct = default)
        => _dbContext.MemberLevels.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task AddMemberLevelAsync(MemberLevel level, CancellationToken ct = default)
        => await _dbContext.MemberLevels.AddAsync(level, ct);

    public Task RemoveMemberLevelAsync(MemberLevel level, CancellationToken ct = default)
    {
        _dbContext.MemberLevels.Remove(level);
        return Task.CompletedTask;
    }

    // ---- P2.4 会员档案 ----

    public Task<List<MemberProfile>> ListMembersAsync(CancellationToken ct = default)
        => _dbContext.Members.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public Task<List<MemberProfile>> FindMembersByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default)
        => _dbContext.Members.Where(x => ids.Contains(x.Id)).ToListAsync(ct);

    public Task<MemberProfile?> FindMemberByIdAsync(long id, CancellationToken ct = default)
        => _dbContext.Members.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<MemberProfile?> FindMemberByCodeAsync(string code, CancellationToken ct = default)
        => _dbContext.Members.FirstOrDefaultAsync(x => x.Code == code.Trim(), ct);

    public Task<MemberProfile?> FindMemberByPhoneAsync(string phone, CancellationToken ct = default)
        => _dbContext.Members.FirstOrDefaultAsync(x => x.Phone == phone.Trim(), ct);

    public async Task AddMemberAsync(MemberProfile member, CancellationToken ct = default)
        => await _dbContext.Members.AddAsync(member, ct);

    public Task<List<MemberBrandLevel>> ListMemberBrandLevelsAsync(CancellationToken ct = default)
        => _dbContext.MemberBrandLevels.AsNoTracking().OrderBy(x => x.MemberId).ThenBy(x => x.Brand).ToListAsync(ct);

    public Task<List<MemberBrandLevel>> ListMemberBrandLevelsByMemberAsync(long memberId, CancellationToken ct = default)
        => _dbContext.MemberBrandLevels.AsNoTracking().Where(x => x.MemberId == memberId).OrderBy(x => x.Brand).ToListAsync(ct);

    public async Task AddMemberBrandLevelAsync(MemberBrandLevel level, CancellationToken ct = default)
        => await _dbContext.MemberBrandLevels.AddAsync(level, ct);

    public Task RemoveMemberBrandLevelAsync(MemberBrandLevel level, CancellationToken ct = default)
    {
        _dbContext.MemberBrandLevels.Remove(level);
        return Task.CompletedTask;
    }

    public Task<List<MemberLog>> ListMemberLogsAsync(CancellationToken ct = default)
        => _dbContext.MemberLogs.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public async Task AddMemberLogAsync(MemberLog log, CancellationToken ct = default)
        => await _dbContext.MemberLogs.AddAsync(log, ct);

    public Task<List<MemberMerge>> ListMemberMergesAsync(CancellationToken ct = default)
        => _dbContext.MemberMerges.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public Task<MemberMerge?> FindMemberMergeByNoAsync(string mergeNo, CancellationToken ct = default)
        => _dbContext.MemberMerges.FirstOrDefaultAsync(x => x.MergeNo == mergeNo.Trim(), ct);

    public Task<MemberMerge?> FindMemberMergeBySourceAsync(long sourceMemberId, CancellationToken ct = default)
        => _dbContext.MemberMerges.FirstOrDefaultAsync(x => x.SourceMemberId == sourceMemberId, ct);

    public async Task AddMemberMergeAsync(MemberMerge merge, CancellationToken ct = default)
        => await _dbContext.MemberMerges.AddAsync(merge, ct);

    public Task<List<MemberCoupon>> ListMemberCouponsAsync(CancellationToken ct = default)
        => _dbContext.MemberCoupons.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public async Task AddMemberCouponAsync(MemberCoupon coupon, CancellationToken ct = default)
        => await _dbContext.MemberCoupons.AddAsync(coupon, ct);

    public Task<int> TransferUnusedMemberCouponsAsync(long sourceMemberId, long targetMemberId, CancellationToken ct = default)
        => _dbContext.MemberCoupons
            .Where(x => x.MemberId == sourceMemberId && x.Status == "UNUSED")
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.MemberId, targetMemberId), ct);

    public Task<List<RechargeOrder>> ListRechargeOrdersAsync(CancellationToken ct = default)
        => _dbContext.RechargeOrders.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public Task<List<MemberQuantityRight>> ListMemberQuantityRightsAsync(CancellationToken ct = default)
        => _dbContext.MemberQuantityRights.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public Task<List<MemberAmountRight>> ListMemberAmountRightsAsync(CancellationToken ct = default)
        => _dbContext.MemberAmountRights.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public Task<List<MemberTargetPlan>> ListMemberTargetPlansAsync(CancellationToken ct = default)
        => _dbContext.MemberTargetPlans.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public Task<List<SalesOrder>> ListSalesOrdersAsync(CancellationToken ct = default)
        => _dbContext.SalesOrders.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public Task<List<SalesOrderItem>> ListSalesOrderItemsAsync(CancellationToken ct = default)
        => _dbContext.SalesOrderItems.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    // ---- P2.3 库存 / 盘点 / 流水 ----

    public Task<List<InventoryDoc>> ListInventoryDocsAsync(CancellationToken ct = default)
        => _dbContext.InventoryDocs.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public async Task AddInventoryDocAsync(InventoryDoc doc, CancellationToken ct = default)
        => await _dbContext.InventoryDocs.AddAsync(doc, ct);

    public Task<List<InventoryDocItem>> ListInventoryDocItemsAsync(CancellationToken ct = default)
        => _dbContext.InventoryDocItems.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public async Task AddInventoryDocItemAsync(InventoryDocItem item, CancellationToken ct = default)
        => await _dbContext.InventoryDocItems.AddAsync(item, ct);

    public Task<List<StockLog>> ListStockLogsAsync(CancellationToken ct = default)
        => _dbContext.StockLogs.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

    public async Task AddStockLogAsync(StockLog log, CancellationToken ct = default)
        => await _dbContext.StockLogs.AddAsync(log, ct);

    public Task<List<TurnoverWarningSnapshot>> ListTurnoverWarningSnapshotsAsync(CancellationToken ct = default)
        => _dbContext.TurnoverWarningSnapshots.AsNoTracking().OrderBy(x => x.SnapshotDate).ToListAsync(ct);

    public async Task AddTurnoverWarningSnapshotAsync(TurnoverWarningSnapshot snapshot, CancellationToken ct = default)
        => await _dbContext.TurnoverWarningSnapshots.AddAsync(snapshot, ct);

    public Task<int> DeductStockAtomicallyAsync(long goodsId, decimal qty, CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        var scaled = PosMath.RoundHalfUp(qty, PosMath.QuantityScale);
        return _dbContext.Products
            .Where(x => x.Id == goodsId && x.Stock >= scaled)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Stock, x => x.Stock - scaled)
                .SetProperty(x => x.UpdatedAtUtc, nowUtc), ct);
    }

    public Task<int> AddStockAtomicallyAsync(long goodsId, decimal qty, CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        var scaled = PosMath.RoundHalfUp(qty, PosMath.QuantityScale);
        return _dbContext.Products
            .Where(x => x.Id == goodsId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Stock, x => x.Stock + scaled)
                .SetProperty(x => x.UpdatedAtUtc, nowUtc), ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
        {
            await _transaction.DisposeAsync();
            _transaction = null;
        }

        await _dbContext.DisposeAsync();
    }
}
