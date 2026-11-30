using System.Reflection;
using Microsoft.EntityFrameworkCore;
using WanxiangPOS.Application.System;
using Xunit;

namespace WanxiangPOS.IntegrationTests;

public sealed class LayerBoundaryTests
{
    [Fact]
    public void ApplicationAssembly_MustNotDependOnInfrastructureOrEfCore()
    {
        var appAssembly = typeof(StartupRuntimeService).Assembly;
        var referenced = appAssembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain(referenced, name =>
            string.Equals(name, "WanxiangPOS.Infrastructure", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, name =>
            name is not null && name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, name =>
            name is not null && name.StartsWith("Microsoft.Data.Sqlite", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task WanxiangDbContext_ModelMatchesInitialCreateMigrationWithoutPendingChanges()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"wx_model_check_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var dbPath = Path.Combine(tempDir, "model.db");
            var options = new DbContextOptionsBuilder<WanxiangPOS.Infrastructure.Persistence.WanxiangDbContext>()
                .UseSqlite(
                    $"Data Source={dbPath};Pooling=False;",
                    sqlite => sqlite.MigrationsAssembly(typeof(WanxiangPOS.Infrastructure.Persistence.WanxiangDbContext).Assembly.FullName))
                .Options;

            await using var db = new WanxiangPOS.Infrastructure.Persistence.WanxiangDbContext(options);
            Assert.False(db.Database.HasPendingModelChanges());
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
