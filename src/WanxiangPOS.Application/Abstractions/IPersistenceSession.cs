using WanxiangPOS.Domain.Goods;
using WanxiangPOS.Domain.Inventory;
using WanxiangPOS.Domain.Members;
using WanxiangPOS.Domain.System;

namespace WanxiangPOS.Application.Abstractions;

/// <summary>
/// 短生命周期持久化会话契约：解耦 Application 与 Infrastructure 中的 WanxiangDbContext。
/// </summary>
public interface IPersistenceSession : IAsyncDisposable
{
    Task BeginTransactionAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    Task<StoreProfile?> GetPrimaryStoreProfileAsync(CancellationToken ct = default);
    Task AddStoreProfileAsync(StoreProfile profile, CancellationToken ct = default);
    Task<int> AdjustCashFloatAtomicallyAsync(long storeId, decimal delta, CancellationToken ct = default);

    Task<AppUser?> FindUserByUsernameAsync(string username, CancellationToken ct = default);
    Task<AppUser?> FindUserByIdAsync(long userId, CancellationToken ct = default);
    Task<List<AppUser>> ListUsersAsync(CancellationToken ct = default);
    Task AddUserAsync(AppUser user, CancellationToken ct = default);
    Task RemoveUserAsync(AppUser user, CancellationToken ct = default);

    Task<Role?> FindRoleByIdAsync(long roleId, CancellationToken ct = default);
    Task<Role?> FindRoleByCodeAsync(string roleCode, CancellationToken ct = default);
    Task<List<Role>> ListRolesAsync(CancellationToken ct = default);
    Task AddRoleAsync(Role role, CancellationToken ct = default);
    Task RemoveRoleAsync(Role role, CancellationToken ct = default);

    Task<List<UserRole>> ListUserRolesAsync(CancellationToken ct = default);
    Task<List<UserRole>> ListUserRolesByUserAsync(long userId, CancellationToken ct = default);
    Task<List<UserRole>> ListUserRolesByRoleAsync(long roleId, CancellationToken ct = default);
    Task AddUserRoleAsync(UserRole userRole, CancellationToken ct = default);
    Task RemoveUserRoleAsync(UserRole userRole, CancellationToken ct = default);

    Task<List<RolePermission>> ListRolePermissionsAsync(CancellationToken ct = default);
    Task<List<RolePermission>> ListRolePermissionsByRoleAsync(long roleId, CancellationToken ct = default);
    Task AddRolePermissionAsync(RolePermission rolePermission, CancellationToken ct = default);
    Task RemoveRolePermissionAsync(RolePermission rolePermission, CancellationToken ct = default);

    Task<PrintConfig?> GetPrintConfigAsync(CancellationToken ct = default);
    Task AddPrintConfigAsync(PrintConfig config, CancellationToken ct = default);
    Task<BusinessStrategy?> GetBusinessStrategyAsync(CancellationToken ct = default);
    Task AddBusinessStrategyAsync(BusinessStrategy strategy, CancellationToken ct = default);
    Task<List<BrandConfig>> ListBrandConfigsAsync(CancellationToken ct = default);
    Task<BrandConfig?> FindBrandConfigByCodeAsync(string brandCode, CancellationToken ct = default);
    Task AddBrandConfigAsync(BrandConfig config, CancellationToken ct = default);
    Task RemoveBrandConfigAsync(BrandConfig config, CancellationToken ct = default);

    // P2.2 商品资料域
    Task<List<ProductBrand>> ListProductBrandsAsync(CancellationToken ct = default);
    Task<ProductBrand?> FindProductBrandByIdAsync(long id, CancellationToken ct = default);
    Task<ProductBrand?> FindProductBrandByNameAsync(string name, CancellationToken ct = default);
    Task AddProductBrandAsync(ProductBrand brand, CancellationToken ct = default);
    Task RemoveProductBrandAsync(ProductBrand brand, CancellationToken ct = default);

    Task<List<ProductCategory>> ListProductCategoriesAsync(CancellationToken ct = default);
    Task<ProductCategory?> FindProductCategoryByIdAsync(long id, CancellationToken ct = default);
    Task AddProductCategoryAsync(ProductCategory category, CancellationToken ct = default);
    Task RemoveProductCategoryAsync(ProductCategory category, CancellationToken ct = default);

    Task<List<Product>> ListProductsAsync(CancellationToken ct = default);
    Task<Product?> FindProductByIdAsync(long id, CancellationToken ct = default);
    Task<Product?> FindProductByBarcodeAsync(string barcode, CancellationToken ct = default);
    Task AddProductAsync(Product product, CancellationToken ct = default);
    Task RemoveProductAsync(Product product, CancellationToken ct = default);

    Task<List<ProductCombo>> ListProductCombosAsync(CancellationToken ct = default);
    Task<List<ProductCombo>> ListCombosByGoodsIdAsync(long comboGoodsId, CancellationToken ct = default);
    Task AddProductComboAsync(ProductCombo combo, CancellationToken ct = default);
    Task RemoveProductComboAsync(ProductCombo combo, CancellationToken ct = default);

    Task<List<SkuLevelPrice>> ListSkuLevelPricesAsync(CancellationToken ct = default);
    Task<List<SkuLevelPrice>> ListLevelPricesBySkuAsync(long skuId, CancellationToken ct = default);
    Task<SkuLevelPrice?> FindLevelPriceAsync(long skuId, string levelCode, CancellationToken ct = default);
    Task AddLevelPriceAsync(SkuLevelPrice price, CancellationToken ct = default);
    Task RemoveLevelPriceAsync(SkuLevelPrice price, CancellationToken ct = default);

    Task<List<MemberLevel>> ListMemberLevelsAsync(CancellationToken ct = default);
    Task<MemberLevel?> FindMemberLevelByCodeAsync(string levelCode, CancellationToken ct = default);
    Task<MemberLevel?> FindMemberLevelByIdAsync(long id, CancellationToken ct = default);
    Task AddMemberLevelAsync(MemberLevel level, CancellationToken ct = default);
    Task RemoveMemberLevelAsync(MemberLevel level, CancellationToken ct = default);

    // P2.4 会员档案
    Task<List<MemberProfile>> ListMembersAsync(CancellationToken ct = default);
    Task<List<MemberProfile>> FindMembersByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default);
    Task<MemberProfile?> FindMemberByIdAsync(long id, CancellationToken ct = default);
    Task<MemberProfile?> FindMemberByCodeAsync(string code, CancellationToken ct = default);
    Task<MemberProfile?> FindMemberByPhoneAsync(string phone, CancellationToken ct = default);
    Task AddMemberAsync(MemberProfile member, CancellationToken ct = default);

    Task<List<MemberBrandLevel>> ListMemberBrandLevelsAsync(CancellationToken ct = default);
    Task<List<MemberBrandLevel>> ListMemberBrandLevelsByMemberAsync(long memberId, CancellationToken ct = default);
    Task AddMemberBrandLevelAsync(MemberBrandLevel level, CancellationToken ct = default);
    Task RemoveMemberBrandLevelAsync(MemberBrandLevel level, CancellationToken ct = default);

    Task<List<MemberLog>> ListMemberLogsAsync(CancellationToken ct = default);
    Task AddMemberLogAsync(MemberLog log, CancellationToken ct = default);

    Task<List<MemberMerge>> ListMemberMergesAsync(CancellationToken ct = default);
    Task<MemberMerge?> FindMemberMergeByNoAsync(string mergeNo, CancellationToken ct = default);
    Task<MemberMerge?> FindMemberMergeBySourceAsync(long sourceMemberId, CancellationToken ct = default);
    Task AddMemberMergeAsync(MemberMerge merge, CancellationToken ct = default);

    Task<List<MemberCoupon>> ListMemberCouponsAsync(CancellationToken ct = default);
    Task AddMemberCouponAsync(MemberCoupon coupon, CancellationToken ct = default);
    Task<int> TransferUnusedMemberCouponsAsync(long sourceMemberId, long targetMemberId, CancellationToken ct = default);
    Task<List<RechargeOrder>> ListRechargeOrdersAsync(CancellationToken ct = default);
    Task<List<MemberQuantityRight>> ListMemberQuantityRightsAsync(CancellationToken ct = default);
    Task<List<MemberAmountRight>> ListMemberAmountRightsAsync(CancellationToken ct = default);
    Task<List<MemberTargetPlan>> ListMemberTargetPlansAsync(CancellationToken ct = default);
    Task<List<SalesOrder>> ListSalesOrdersAsync(CancellationToken ct = default);
    Task<List<SalesOrderItem>> ListSalesOrderItemsAsync(CancellationToken ct = default);

    // P2.3 库存 / 盘点 / 流水
    Task<List<InventoryDoc>> ListInventoryDocsAsync(CancellationToken ct = default);
    Task AddInventoryDocAsync(InventoryDoc doc, CancellationToken ct = default);
    Task<List<InventoryDocItem>> ListInventoryDocItemsAsync(CancellationToken ct = default);
    Task AddInventoryDocItemAsync(InventoryDocItem item, CancellationToken ct = default);
    Task<List<StockLog>> ListStockLogsAsync(CancellationToken ct = default);
    Task AddStockLogAsync(StockLog log, CancellationToken ct = default);
    Task<List<TurnoverWarningSnapshot>> ListTurnoverWarningSnapshotsAsync(CancellationToken ct = default);
    Task AddTurnoverWarningSnapshotAsync(TurnoverWarningSnapshot snapshot, CancellationToken ct = default);
    /// <summary>原子扣减库存，返回受影响行数（旧版 CAS：WHERE stock &gt;= qty）。</summary>
    Task<int> DeductStockAtomicallyAsync(long goodsId, decimal qty, CancellationToken ct = default);
    /// <summary>原子加回库存（退货/会员退回），返回受影响行数。</summary>
    Task<int> AddStockAtomicallyAsync(long goodsId, decimal qty, CancellationToken ct = default);
}

/// <summary>
/// 按业务用例创建短生命周期持久化会话，严禁跨界面长持有 DbContext。
/// </summary>
public interface IPersistenceSessionFactory
{
    Task<IPersistenceSession> CreateSessionAsync(CancellationToken ct = default);
}
