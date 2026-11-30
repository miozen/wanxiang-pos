using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace PoC1.SqliteEfCore;

public sealed record CheckoutOutcome(string OrderNo, decimal TotalAmount, bool WasReplayed);

public sealed class PoCBusinessService
{
    private readonly IDbContextFactory<PoCDbContext> _factory;
    private readonly SqliteWriteCoordinator _coordinator;

    public PoCBusinessService(IDbContextFactory<PoCDbContext> factory, SqliteWriteCoordinator coordinator)
    {
        _factory = factory;
        _coordinator = coordinator;
    }

    public async Task<CheckoutOutcome> CheckoutAsync(
        string requestNo,
        long goodsId,
        decimal quantity,
        long? memberId = null,
        bool injectCrashBeforeCommit = false,
        bool useCoordinator = true)
    {
        Task<CheckoutOutcome> Execute() => CheckoutCoreAsync(requestNo, goodsId, quantity, memberId, injectCrashBeforeCommit);
        return useCoordinator ? await _coordinator.RunAsync(Execute) : await Execute();
    }

    private async Task<CheckoutOutcome> CheckoutCoreAsync(
        string requestNo,
        long goodsId,
        decimal quantity,
        long? memberId,
        bool injectCrashBeforeCommit)
    {
        await using var db = await _factory.CreateDbContextAsync();

        // 1. 幂等快速回放检查
        var existing = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.RequestNo == requestNo);
        if (existing is not null)
        {
            return new CheckoutOutcome(existing.OrderNo, existing.PayAmount, true);
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            var goods = await db.Goods.AsNoTracking().FirstOrDefaultAsync(g => g.Id == goodsId)
                ?? throw new InvalidOperationException("Goods not found");

            decimal lineTotal = PosMath.RoundHalfUp(goods.SalePrice * quantity, 2);

            // 2. 原子条件扣减库存（不依赖外部锁，使用定点整数原生 SQL/EF ExecuteUpdate）
            long qtyMilli = PosMath.ToFixedInt(quantity, 3);
            int stockAffected = await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE sim_goods SET stock = stock - {qtyMilli} WHERE Id = {goodsId} AND stock >= {qtyMilli}");
            if (stockAffected != 1)
            {
                throw new InvalidOperationException("STOCK_NOT_ENOUGH");
            }

            if (memberId.HasValue)
            {
                long payCents = PosMath.ToFixedInt(lineTotal, 2);
                int balAffected = await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE sim_member SET balance = balance - {payCents} WHERE Id = {memberId.Value} AND balance >= {payCents}");
                if (balAffected != 1)
                {
                    throw new InvalidOperationException("BALANCE_NOT_ENOUGH");
                }
            }

            string orderNo = $"REQ{DateTime.UtcNow:yyyyMMddHHmmssfff}{Random.Shared.Next(100, 999)}";
            var order = new SimOrder
            {
                OrderNo = orderNo,
                RequestNo = requestNo,
                MemberId = memberId,
                TotalAmount = lineTotal,
                PayAmount = lineTotal,
                Status = "PAID",
                CreatedAt = DateTime.Now,
                Details =
                [
                    new SimOrderDetail
                    {
                        GoodsId = goodsId,
                        Quantity = quantity,
                        UnitPrice = goods.SalePrice,
                        LineTotal = lineTotal
                    }
                ]
            };

            db.Orders.Add(order);
            await db.SaveChangesAsync();

            if (injectCrashBeforeCommit)
            {
                throw new InvalidOperationException("SIMULATED_CRASH_BEFORE_COMMIT");
            }

            await tx.CommitAsync();
            return new CheckoutOutcome(orderNo, lineTotal, false);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            await tx.RollbackAsync();
            // 并发同 RequestNo 冲突：回放已提交订单
            await using var replayDb = await _factory.CreateDbContextAsync();
            var committed = await replayDb.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.RequestNo == requestNo);
            if (committed is not null)
            {
                return new CheckoutOutcome(committed.OrderNo, committed.PayAmount, true);
            }
            throw;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task RefundOrderAsync(string reqId, string bizType, string orderNo)
    {
        await _coordinator.RunAsync(async () =>
        {
            await using var db = await _factory.CreateDbContextAsync();
            await using var tx = await db.Database.BeginTransactionAsync();

            db.RefundIdempotents.Add(new SimRefundIdempotent
            {
                ReqId = reqId,
                BizType = bizType,
                OrderNo = orderNo,
                CreatedAt = DateTime.Now
            });

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
            {
                await tx.RollbackAsync();
                throw new InvalidOperationException("POS_REFUND_REPEAT", ex);
            }

            int updated = await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE sim_order SET Status = 'REFUNDED' WHERE OrderNo = {orderNo} AND Status <> 'REFUNDED'");
            if (updated != 1)
            {
                await tx.RollbackAsync();
                throw new InvalidOperationException("POS_REFUND_REPEAT");
            }

            await tx.CommitAsync();
            return true;
        });
    }

    public static async Task<string> BackupOnlineAndVerifyIntegrityAsync(string sourceDbPath, string backupDbPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(backupDbPath)!);
        if (File.Exists(backupDbPath)) File.Delete(backupDbPath);

        await using var source = new SqliteConnection($"Data Source={sourceDbPath};Pooling=False");
        await using var destination = new SqliteConnection($"Data Source={backupDbPath};Pooling=False");
        await source.OpenAsync();
        await destination.OpenAsync();

        source.BackupDatabase(destination);

        await using var checkCmd = destination.CreateCommand();
        checkCmd.CommandText = "PRAGMA integrity_check;";
        string? integrity = (await checkCmd.ExecuteScalarAsync())?.ToString();
        return integrity ?? string.Empty;
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
        => ex.InnerException is SqliteException sqliteEx &&
           (sqliteEx.SqliteErrorCode == 19 &&
            (sqliteEx.SqliteExtendedErrorCode == 2067 || sqliteEx.SqliteExtendedErrorCode == 1555 || sqliteEx.SqliteExtendedErrorCode == 19));
}
