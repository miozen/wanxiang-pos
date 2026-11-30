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
}

/// <summary>
/// 按业务用例创建短生命周期持久化会话，严禁跨界面长持有 DbContext。
/// </summary>
public interface IPersistenceSessionFactory
{
    Task<IPersistenceSession> CreateSessionAsync(CancellationToken ct = default);
}
