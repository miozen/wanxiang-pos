using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PoC1.SqliteEfCore;
using PoC1.SqliteEfCore.Migrations;
using Xunit;
using Xunit.Abstractions;

namespace PoC1.SqliteEfCore.Tests;

public sealed class PoC1Tests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly string _tempDir;
    private readonly string _dbPath;
    private readonly PoCDbContextFactory _factory;

    public PoC1Tests(ITestOutputHelper output)
    {
        _output = output;
        string? dataRoot = Environment.GetEnvironmentVariable("WANXIANG_DATA_ROOT");
        string baseDir = !string.IsNullOrWhiteSpace(dataRoot)
            ? Path.Combine(dataRoot, "test", "poc1")
            : Path.Combine(Path.GetTempPath(), "wanxiang-poc1");
        _tempDir = Path.Combine(baseDir, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "poc1.db");
        _factory = new PoCDbContextFactory(_dbPath);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignore transient cleanup locks in temp dir
        }
    }

    private sealed class PoCDbContextFactory : IDbContextFactory<PoCDbContext>
    {
        private readonly DbContextOptions<PoCDbContext> _options;
        private readonly DbContextOptions<PoCDbContext> _failingOptions;

        public PoCDbContextFactory(string dbPath)
        {
            var connStr = $"Data Source={dbPath};Mode=ReadWriteCreate;Cache=Shared";
            var interceptor = new SqlitePragmaInterceptor(5000);
            _options = new DbContextOptionsBuilder<PoCDbContext>()
                .UseSqlite(connStr)
                .AddInterceptors(interceptor)
                .Options;
            _failingOptions = new DbContextOptionsBuilder<PoCDbContext>()
                .UseSqlite(connStr)
                .AddInterceptors(interceptor)
                .Options;
        }

        public PoCDbContext CreateDbContext() => new(_options);
        public Task<PoCDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(CreateDbContext());
        public FailingMigrationDbContext CreateFailingContext() => new(_failingOptions);
    }

    private async Task ApplyInitialAndV2MigrationsAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261130090002_AddOrderNoteAndIndex");
    }

    [Fact]
    public async Task CrudAndFixedPointStorageWorkWithDistinctScales()
    {
        await ApplyInitialAndV2MigrationsAsync();

        await using (var db = await _factory.CreateDbContextAsync())
        {
            db.Goods.Add(new SimGoods
            {
                Barcode = "6901234567890",
                Name = "散装茶叶",
                SalePrice = 12.34m,   // scale 2 -> 1234
                Stock = 5.678m        // scale 3 -> 5678 (非机械乘100)
            });
            await db.SaveChangesAsync();
        }

        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = await db.Goods.SingleAsync(x => x.Barcode == "6901234567890");
            Assert.Equal(12.34m, g.SalePrice);
            Assert.Equal(5.678m, g.Stock);

            g.SalePrice = 15.99m;
            await db.SaveChangesAsync();
        }

        // 直接检查底层 SQLite 存储类型与原始定点整数值
        await using var conn = new SqliteConnection($"Data Source={_dbPath};Pooling=False");
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT typeof(sale_price), sale_price, typeof(stock), stock FROM sim_goods WHERE Barcode = '6901234567890'";
        await using var reader = await cmd.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal("integer", reader.GetString(0));
        Assert.Equal(1599L, reader.GetInt64(1));
        Assert.Equal("integer", reader.GetString(2));
        Assert.Equal(5678L, reader.GetInt64(3));

        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = await db.Goods.SingleAsync();
            db.Goods.Remove(g);
            await db.SaveChangesAsync();
            Assert.Equal(0, await db.Goods.CountAsync());
        }
    }

    [Theory]
    [InlineData("0.005", 2, "0.01")]
    [InlineData("-0.005", 2, "-0.01")]
    [InlineData("1.005", 2, "1.01")]
    [InlineData("-1.005", 2, "-1.01")]
    [InlineData("1.015", 2, "1.02")]
    [InlineData("-1.015", 2, "-1.02")]
    [InlineData("10.004", 2, "10.00")]
    [InlineData("-10.004", 2, "-10.00")]
    [InlineData("1.2345", 3, "1.235")]
    [InlineData("-1.2345", 3, "-1.235")]
    [InlineData("0.000", 2, "0.00")]
    public void HalfUpRoundingMatchesJavaSemanticsAcrossPositiveNegativeAndBoundaryValues(
        string inputStr, int decimals, string expectedStr)
    {
        decimal input = decimal.Parse(inputStr);
        decimal expected = decimal.Parse(expectedStr);

        decimal actual = PosMath.RoundHalfUp(input, decimals);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void DefaultToEvenDiffersFromHalfUpConfirmingExplicitAwayFromZeroIsRequired()
    {
        // 验证为什么必须显式指定 MidpointRounding.AwayFromZero：默认 ToEven 会将 1.005 舍入为 1.00
        Assert.Equal(1.00m, Math.Round(1.005m, 2));
        Assert.Equal(1.01m, PosMath.RoundHalfUp(1.005m, 2));
        Assert.Equal(-1.01m, PosMath.RoundHalfUp(-1.005m, 2));
    }

    [Fact]
    public async Task TransactionRollbackLeavesZeroPartialWritesAcrossTables()
    {
        await ApplyInitialAndV2MigrationsAsync();
        long goodsId, memberId;
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = new SimGoods { Barcode = "TX-1", Name = "测试商品", SalePrice = 10.00m, Stock = 5.000m };
            var m = new SimMember { Phone = "13800000001", Balance = 50.00m };
            db.Goods.Add(g);
            db.Members.Add(m);
            await db.SaveChangesAsync();
            goodsId = g.Id;
            memberId = m.Id;
        }

        var svc = new PoCBusinessService(_factory, new SqliteWriteCoordinator());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.CheckoutAsync("REQ-ROLLBACK-1", goodsId, 2.000m, memberId, injectCrashBeforeCommit: true));

        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = await db.Goods.SingleAsync(x => x.Id == goodsId);
            var m = await db.Members.SingleAsync(x => x.Id == memberId);
            Assert.Equal(5.000m, g.Stock);
            Assert.Equal(50.00m, m.Balance);
            Assert.Equal(0, await db.Orders.CountAsync());
            Assert.Equal(0, await db.OrderDetails.CountAsync());
        }
    }

    [Fact]
    public async Task ConcurrentAtomicStockAndBalanceDeductionsNeverOversellOrGoNegative()
    {
        await ApplyInitialAndV2MigrationsAsync();
        long goodsId, memberId;
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = new SimGoods { Barcode = "CONC-1", Name = "限量商品", SalePrice = 10.00m, Stock = 5.000m };
            var m = new SimMember { Phone = "13800000002", Balance = 45.00m }; // 仅够买4件(40元)，第5件余额不足
            db.Goods.Add(g);
            db.Members.Add(m);
            await db.SaveChangesAsync();
            goodsId = g.Id;
            memberId = m.Id;
        }

        var svc = new PoCBusinessService(_factory, new SqliteWriteCoordinator());
        int totalTasks = 20;
        var tasks = Enumerable.Range(0, totalTasks).Select(async i =>
        {
            try
            {
                await svc.CheckoutAsync($"REQ-CONC-{i}", goodsId, 1.000m, memberId, useCoordinator: true);
                return "OK";
            }
            catch (InvalidOperationException ex)
            {
                return ex.Message;
            }
        });

        string[] results = await Task.WhenAll(tasks);
        int okCount = results.Count(r => r == "OK");
        int balFailCount = results.Count(r => r == "BALANCE_NOT_ENOUGH");

        _output.WriteLine($"Coordinated concurrency: OK={okCount}, BALANCE_NOT_ENOUGH={balFailCount}");
        Assert.Equal(4, okCount);
        Assert.Equal(16, balFailCount);

        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = await db.Goods.SingleAsync(x => x.Id == goodsId);
            var m = await db.Members.SingleAsync(x => x.Id == memberId);
            Assert.Equal(1.000m, g.Stock);
            Assert.Equal(5.00m, m.Balance);
            Assert.Equal(4, await db.Orders.CountAsync());
        }
    }

    [Fact]
    public async Task RawConcurrentWritesWithoutCoordinatorTestWalAndBusyTimeoutBehavior()
    {
        await ApplyInitialAndV2MigrationsAsync();
        long goodsId;
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = new SimGoods { Barcode = "RAW-CONC", Name = "WAL测试商品", SalePrice = 5.00m, Stock = 8.000m };
            db.Goods.Add(g);
            await db.SaveChangesAsync();
            goodsId = g.Id;
        }

        // 不使用应用层 SemaphoreSlim，仅依赖 SQLite WAL + busy_timeout=5000，观测真实并发争用表现
        var svc = new PoCBusinessService(_factory, new SqliteWriteCoordinator());
        var tasks = Enumerable.Range(0, 12).Select(async i =>
        {
            try
            {
                await svc.CheckoutAsync($"REQ-RAW-{i}", goodsId, 1.000m, memberId: null, useCoordinator: false);
                return "OK";
            }
            catch (SqliteException ex)
            {
                return $"SQLITE_{ex.SqliteErrorCode}";
            }
            catch (InvalidOperationException ex)
            {
                return ex.Message;
            }
        });

        string[] results = await Task.WhenAll(tasks);
        int okCount = results.Count(r => r == "OK");
        int stockOutCount = results.Count(r => r == "STOCK_NOT_ENOUGH");
        int sqliteBusyCount = results.Count(r => r.StartsWith("SQLITE_"));

        _output.WriteLine($"Raw WAL concurrency (no coordinator): OK={okCount}, STOCK_NOT_ENOUGH={stockOutCount}, SQLITE_ERR={sqliteBusyCount}");
        // 注意：SQLite 在 BEGIN DEFERRED + 读后写升级写锁时会绕过 busy_timeout 立即抛 SQLITE_BUSY (code 5)！
        // 即使如此，库存绝对不能超卖或变负；若发生 SQLITE_5 刚好实证了需要写协调器或 BEGIN IMMEDIATE！
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = await db.Goods.SingleAsync(x => x.Id == goodsId);
            Assert.Equal(8.000m - okCount, g.Stock);
            Assert.True(g.Stock >= 0m);
        }
    }

    [Fact]
    public async Task EfCoreExecuteUpdateWithValueConverterTranslatesOrRevealsLimitation()
    {
        await ApplyInitialAndV2MigrationsAsync();
        long goodsId;
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = new SimGoods { Barcode = "EF-UPD", Name = "ExecuteUpdate测试", SalePrice = 10m, Stock = 10.000m };
            db.Goods.Add(g);
            await db.SaveChangesAsync();
            goodsId = g.Id;
        }

        await using (var db = await _factory.CreateDbContextAsync())
        {
            // 测试 EF Core 10 对带 ValueConverter<decimal, long> 字段在 ExecuteUpdateAsync 中做算术表达式的支持情况
            decimal qty = 2.500m;
            int rows = await db.Goods
                .Where(g => g.Id == goodsId && g.Stock >= qty)
                .ExecuteUpdateAsync(s => s.SetProperty(g => g.Stock, g => g.Stock - qty));
            Assert.Equal(1, rows);
        }

        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = await db.Goods.SingleAsync(x => x.Id == goodsId);
            Assert.Equal(7.500m, g.Stock);
        }
    }

    [Fact]
    public async Task IdempotencySupportsSettlementReplayAndRefundRejection()
    {
        await ApplyInitialAndV2MigrationsAsync();
        long goodsId;
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = new SimGoods { Barcode = "IDEM-1", Name = "幂等商品", SalePrice = 8.50m, Stock = 10.000m };
            db.Goods.Add(g);
            await db.SaveChangesAsync();
            goodsId = g.Id;
        }

        var svc = new PoCBusinessService(_factory, new SqliteWriteCoordinator());
        var first = await svc.CheckoutAsync("REQ-IDEM-1", goodsId, 2.000m);
        var replay = await svc.CheckoutAsync("REQ-IDEM-1", goodsId, 2.000m);

        Assert.False(first.WasReplayed);
        Assert.True(replay.WasReplayed);
        Assert.Equal(first.OrderNo, replay.OrderNo);
        Assert.Equal(17.00m, replay.TotalAmount);

        await using (var db = await _factory.CreateDbContextAsync())
        {
            Assert.Equal(8.000m, (await db.Goods.SingleAsync(x => x.Id == goodsId)).Stock);
        }

        // 退款幂等键 (ReqId, BizType) 防重拒绝
        await svc.RefundOrderAsync("REF-1", "FULL_REFUND", first.OrderNo);
        var repeatEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.RefundOrderAsync("REF-1", "FULL_REFUND", first.OrderNo));
        Assert.Equal("POS_REFUND_REPEAT", repeatEx.Message);
    }

    [Fact]
    public async Task EfCoreMigrationsUpgradeAndRollbackSafelyOnFailure()
    {
        // 1. 先升级到 V1
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261130090001_InitialCreate");

            db.Goods.Add(new SimGoods { Barcode = "MIG-1", Name = "迁移保留商品", SalePrice = 9.90m, Stock = 3.000m });
            await db.SaveChangesAsync();
        }

        // 2. 升级到 V2
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261130090002_AddOrderNoteAndIndex");

            var applied = await db.Database.GetAppliedMigrationsAsync();
            Assert.Equal(["20261130090001_InitialCreate", "20261130090002_AddOrderNoteAndIndex"], applied);
            Assert.Equal("迁移保留商品", (await db.Goods.SingleAsync()).Name);
        }

        // 3. 尝试执行包含故障的 V3 迁移，验证 SQLite 事务回滚保护：不残留 TempColBeforeFailure，不写入历史表
        await using (var failDb = _factory.CreateFailingContext())
        {
            var migrator = failDb.GetService<IMigrator>();
            await Assert.ThrowsAnyAsync<Exception>(() => migrator.MigrateAsync("20261130090003_BrokenUpgrade"));
        }

        await using (var verifyDb = await _factory.CreateDbContextAsync())
        {
            var applied = (await verifyDb.Database.GetAppliedMigrationsAsync()).ToList();
            Assert.DoesNotContain("20261130090003_BrokenUpgrade", applied);
            Assert.Equal(2, applied.Count);

            await using var conn = new SqliteConnection($"Data Source={_dbPath};Pooling=False");
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('sim_order') WHERE name = 'TempColBeforeFailure';";
            long colCount = (long)(await cmd.ExecuteScalarAsync())!;
            Assert.Equal(0L, colCount);
        }
    }

    [Fact]
    public async Task OnlineBackupDuringConcurrentWritesProducesConsistentRestorableDatabase()
    {
        await ApplyInitialAndV2MigrationsAsync();
        long goodsId;
        await using (var db = await _factory.CreateDbContextAsync())
        {
            var g = new SimGoods { Barcode = "BAK-1", Name = "热备商品", SalePrice = 2.50m, Stock = 100.000m };
            db.Goods.Add(g);
            await db.SaveChangesAsync();
            goodsId = g.Id;
        }

        var svc = new PoCBusinessService(_factory, new SqliteWriteCoordinator());
        using var cts = new CancellationTokenSource();
        var atLeastFiveOrders = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // 后台持续写入交易
        var writerTask = Task.Run(async () =>
        {
            int seq = 0;
            while (!cts.Token.IsCancellationRequested && seq < 30)
            {
                await svc.CheckoutAsync($"REQ-BAK-{seq++}", goodsId, 1.000m);
                if (seq == 5) atLeastFiveOrders.TrySetResult();
                await Task.Delay(5, cts.Token).ContinueWith(_ => { });
            }
        });

        await atLeastFiveOrders.Task;
        string backupPath = Path.Combine(_tempDir, "online_backup.db");
        string integrity = await PoCBusinessService.BackupOnlineAndVerifyIntegrityAsync(_dbPath, backupPath);
        cts.Cancel();
        await writerTask;

        Assert.Equal("ok", integrity);

        // 验证备份库可独立打开、行数与库存扣减和订单总额完全自洽
        var backupOptions = new DbContextOptionsBuilder<PoCDbContext>()
            .UseSqlite($"Data Source={backupPath};Pooling=False")
            .Options;
        await using (var bakDb = new PoCDbContext(backupOptions))
        {
            int orderCount = await bakDb.Orders.CountAsync();
            decimal stockRemaining = (await bakDb.Goods.SingleAsync()).Stock;
            decimal sumPay = await bakDb.Orders.SumAsync(o => o.PayAmount);

            _output.WriteLine($"Online backup snapshot: orders={orderCount}, stock={stockRemaining}, sumPay={sumPay}");
            Assert.True(orderCount >= 5);
            Assert.Equal(100.000m - orderCount, stockRemaining);
            Assert.Equal(orderCount * 2.50m, sumPay);
        }

        // 模拟恢复替换
        string restoredPath = Path.Combine(_tempDir, "restored.db");
        File.Copy(backupPath, restoredPath, overwrite: true);
        var restoredOptions = new DbContextOptionsBuilder<PoCDbContext>()
            .UseSqlite($"Data Source={restoredPath};Pooling=False")
            .Options;
        await using (var resDb = new PoCDbContext(restoredOptions))
        {
            Assert.True(await resDb.Goods.AnyAsync());
        }
    }
}
