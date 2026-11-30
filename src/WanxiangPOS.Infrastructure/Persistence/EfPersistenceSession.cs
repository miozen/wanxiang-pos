using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WanxiangPOS.Application.Abstractions;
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
