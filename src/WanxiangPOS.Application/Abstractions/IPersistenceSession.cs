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
}

/// <summary>
/// 按业务用例创建短生命周期持久化会话，严禁跨界面长持有 DbContext。
/// </summary>
public interface IPersistenceSessionFactory
{
    Task<IPersistenceSession> CreateSessionAsync(CancellationToken ct = default);
}
