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
