using System.IO.Compression;
using System.Text;
using PoC2.BackupCompat;
using Xunit;
using Xunit.Abstractions;

namespace PoC2.BackupCompat.Tests;

public sealed class PoC2Tests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly string _tempDir;

    public PoC2Tests(ITestOutputHelper output)
    {
        _output = output;
        string? dataRoot = Environment.GetEnvironmentVariable("WANXIANG_DATA_ROOT");
        string baseDir = !string.IsNullOrWhiteSpace(dataRoot)
            ? Path.Combine(dataRoot, "test", "poc2")
            : Path.Combine(Path.GetTempPath(), "wanxiang-poc2");
        _tempDir = Path.Combine(baseDir, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    [Fact]
    public void ParserHandlesMultilineInsertsEscapesNullVsEmptyChineseEmojiHexAndDecimal()
    {
        string sqlPath = Path.Combine(_tempDir, "synthetic.sql");
        string sql = """
            -- MariaDB dump 10.19
            CREATE TABLE `synthetic_test` (
              `id` bigint(20) NOT NULL,
              `name` varchar(128) NOT NULL,
              `remark` varchar(255) DEFAULT NULL,
              `amount` decimal(12,2) NOT NULL,
              `blob_col` varbinary(16) DEFAULT NULL,
              PRIMARY KEY (`id`)
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

            INSERT INTO `synthetic_test` VALUES
            (1,'商品\'A\n换行\\反斜杠','',(123.45),0x48656C6C6F),
            (2,'中文测试😊Emoji;含分号与,逗号',NULL,-98.76,X'CAFEBABE'),
            (3,'双单引号''测试',NULL,0.05,_binary 'AB\nC');
            """;
        // 注意第1行 amount 按标准 mysqldump 无外括号：修正为 123.45
        sql = sql.Replace("(123.45)", "123.45");
        File.WriteAllText(sqlPath, sql, new UTF8Encoding(false));

        var rows = new List<(string Table, IReadOnlyList<string> Cols, IReadOnlyList<SqlValue> Vals)>();
        var parser = new MysqldumpSqlParser();
        var res = parser.ParseFile(sqlPath, (t, c, v) => rows.Add((t, c.ToList(), v.ToList())));

        Assert.Equal(3, res.RowCounts["synthetic_test"]);
        Assert.Equal(2, res.Schemas["synthetic_test"].Columns[3].Scale);

        // Row 1: escape + '' empty string + decimal + 0x blob
        Assert.Equal(1L, rows[0].Vals[0].AsInt64());
        Assert.Equal("商品'A\n换行\\反斜杠", rows[0].Vals[1].AsString());
        Assert.False(rows[0].Vals[2].IsNull);
        Assert.Equal(string.Empty, rows[0].Vals[2].AsString());
        Assert.Equal(123.45m, rows[0].Vals[3].AsDecimal());
        Assert.Equal(Encoding.ASCII.GetBytes("Hello"), rows[0].Vals[4].BinaryBytes);

        // Row 2: UTF-8/Emoji/semicolon + NULL + negative decimal + X'...'
        Assert.Equal("中文测试😊Emoji;含分号与,逗号", rows[1].Vals[1].AsString());
        Assert.True(rows[1].Vals[2].IsNull);
        Assert.Equal(-98.76m, rows[1].Vals[3].AsDecimal());
        Assert.Equal(new byte[] { 0xCA, 0xFE, 0xBA, 0xBE }, rows[1].Vals[4].BinaryBytes);

        // Row 3: doubled '' + _binary
        Assert.Equal("双单引号'测试", rows[2].Vals[1].AsString());
        Assert.Equal(0.05m, rows[2].Vals[3].AsDecimal());
        Assert.Equal(new byte[] { (byte)'A', (byte)'B', (byte)'\n', (byte)'C' }, rows[2].Vals[4].BinaryBytes);
    }

    [Fact]
    public void ExtractorBlocksZipSlipAndZipBombAndWrongManifest()
    {
        // 1. Zip Slip 防护
        string slipZip = Path.Combine(_tempDir, "slip.zip");
        using (var z = ZipFile.Open(slipZip, ZipArchiveMode.Create))
        {
            var e = z.CreateEntry("../../evil.txt");
            using var w = new StreamWriter(e.Open());
            w.Write("malicious");
        }
        Assert.Throws<InvalidDataException>(() =>
            SafeBackupExtractor.ExtractAndValidate(slipZip, Path.Combine(_tempDir, "out_slip")));

        // 2. Zip Bomb 体积超限防护
        string bombZip = Path.Combine(_tempDir, "bomb.zip");
        using (var z = ZipFile.Open(bombZip, ZipArchiveMode.Create))
        {
            var e = z.CreateEntry("big.sql");
            using var s = e.Open();
            s.Write(new byte[4096]);
        }
        Assert.Throws<InvalidDataException>(() =>
            SafeBackupExtractor.ExtractAndValidate(bombZip, Path.Combine(_tempDir, "out_bomb"), maxTotalBytes: 1024));

        // 3. 错误 manifest 拒绝
        string badManifestZip = Path.Combine(_tempDir, "bad_manifest.zip");
        using (var z = ZipFile.Open(badManifestZip, ZipArchiveMode.Create))
        {
            var m = z.CreateEntry("backup-manifest.json");
            using (var w = new StreamWriter(m.Open())) w.Write("{\"appName\":\"OtherApp\",\"dbName\":\"other_db\"}");
            var s = z.CreateEntry("other.sql");
            using (var w = new StreamWriter(s.Open())) w.Write("-- empty");
        }
        Assert.Throws<InvalidDataException>(() =>
            SafeBackupExtractor.ExtractAndValidate(badManifestZip, Path.Combine(_tempDir, "out_bad")));
    }

    [Fact]
    public void SyntheticBackupEndToEndImportAndReconciliationPasses()
    {
        string synZip = Path.Combine(_tempDir, "synthetic_backup.zip");
        string manifest = """{"appName":"MoneyPOS","appVersion":"1.0.14","backupTime":"2026-11-30 09:00:00","dbName":"money_pos"}""";
        string sql = """
            CREATE TABLE `gms_brand` (`id` bigint(20) NOT NULL, `name` varchar(64) NOT NULL);
            CREATE TABLE `gms_goods` (`id` bigint(20) NOT NULL, `brand_id` bigint(20), `barcode` varchar(64), `name` varchar(128) NOT NULL, `sale_price` decimal(10,2) NOT NULL, `vip_price` decimal(10,2), `stock` decimal(10,3) NOT NULL);
            CREATE TABLE `pos_sku_level_price` (`id` bigint(20) NOT NULL, `sku_id` bigint(20) NOT NULL, `level_id` varchar(32) NOT NULL, `member_price` decimal(10,2) NOT NULL, `member_coupon` decimal(10,2) NOT NULL);
            CREATE TABLE `ums_member` (`id` bigint(20) NOT NULL, `code` varchar(32), `balance` decimal(12,2) NOT NULL, `coupon` decimal(12,2) NOT NULL, `consume_amount` decimal(12,2) NOT NULL);
            CREATE TABLE `pos_coupon_rule` (`id` bigint(20) NOT NULL, `name` varchar(64), `threshold_amount` decimal(10,2) NOT NULL, `discount_amount` decimal(10,2) NOT NULL);
            CREATE TABLE `pos_member_coupon` (`id` bigint(20) NOT NULL, `member_id` bigint(20) NOT NULL, `rule_id` bigint(20) NOT NULL, `status` varchar(20) NOT NULL, `order_no` varchar(64));
            CREATE TABLE `oms_order` (`id` bigint(20) NOT NULL, `order_no` varchar(64) NOT NULL, `status` varchar(32), `total_amount` decimal(10,2), `pay_amount` decimal(10,2), `final_sales_amount` decimal(10,2), `cost_amount` decimal(10,2), `coupon_amount` decimal(10,2), `use_voucher_amount` decimal(10,2), `manual_discount_amount` decimal(10,2), `create_time` datetime);
            CREATE TABLE `oms_order_detail` (`id` bigint(20) NOT NULL, `order_no` varchar(64) NOT NULL, `goods_id` bigint(20), `quantity` int NOT NULL, `goods_price` decimal(10,2), `coupon` decimal(10,2));
            CREATE TABLE `oms_order_pay` (`id` bigint(20) NOT NULL, `order_no` varchar(64) NOT NULL, `pay_method_code` varchar(32), `pay_amount` decimal(10,2), `original_amount` decimal(10,2), `net_amount` decimal(10,2), `change_allocated` decimal(10,2));
            CREATE TABLE `ums_member_quantity_right` (`id` bigint(20) NOT NULL, `member_id` bigint(20) NOT NULL, `goods_id` bigint(20) NOT NULL, `granted_quantity` int NOT NULL, `remaining_quantity` int NOT NULL);
            CREATE TABLE `ums_member_amount_right` (`id` bigint(20) NOT NULL, `member_id` bigint(20) NOT NULL, `granted_amount` decimal(12,2) NOT NULL, `remaining_amount` decimal(12,2) NOT NULL);
            CREATE TABLE `ums_member_target_plan` (`id` bigint(20) NOT NULL, `member_id` bigint(20) NOT NULL, `target_amount` decimal(12,2) NOT NULL, `progress_amount` decimal(12,2) NOT NULL);

            INSERT INTO `gms_brand` VALUES (1,'测试品牌');
            INSERT INTO `gms_goods` VALUES (101,1,'6901','合成商品',19.99,15.50,12.500);
            INSERT INTO `ums_member` VALUES (2001,'M001',100.05,20.10,50.00);
            INSERT INTO `oms_order` VALUES (3001,'REQ202611300001','PAID',19.99,15.50,15.50,8.00,2.00,0.00,0.00,'2026-11-30 09:00:00');
            INSERT INTO `oms_order_detail` VALUES (4001,'REQ202611300001',101,1,15.50,2.00);
            INSERT INTO `oms_order_pay` VALUES (5001,'REQ202611300001','CASH',15.50,20.00,15.50,4.50);
            """;

        using (var z = ZipFile.Open(synZip, ZipArchiveMode.Create))
        {
            var m = z.CreateEntry("wrapper/backup-manifest.json");
            using (var w = new StreamWriter(m.Open())) w.Write(manifest);
            var s = z.CreateEntry("wrapper/money_pos.sql");
            using (var w = new StreamWriter(s.Open())) w.Write(sql);
            var a = z.CreateEntry("wrapper/assets/sample.png");
            using (var st = a.Open()) st.Write([137, 80, 78, 71]);
        }

        var report = BackupReconciler.ImportAndReconcile(synZip, Path.Combine(_tempDir, "syn_work"));
        Assert.True(report.HasWrapperDirectory);
        Assert.Equal(1, report.AssetCount);
        Assert.All(report.Reconciliations, r => Assert.True(r.IsMatched, $"Mismatch in {r.TableName}"));
    }

    [Fact]
    public void RealLegacyBackupInExternalMigrationDirIsParsedAndReconciledWithoutLeakingData()
    {
        string? dataRoot = Environment.GetEnvironmentVariable("WANXIANG_DATA_ROOT");
        if (string.IsNullOrWhiteSpace(dataRoot))
        {
            _output.WriteLine("SKIPPED: WANXIANG_DATA_ROOT is not set.");
            return;
        }

        string realZip = Path.Combine(dataRoot, "migration", "MoneyPOS_备份_1791803272356.zip");
        if (!File.Exists(realZip))
        {
            _output.WriteLine("SKIPPED: Real backup archive not present at WANXIANG_DATA_ROOT\\migration.");
            return;
        }

        string workDir = Path.Combine(dataRoot, "migration", "poc2_work");
        var report = BackupReconciler.ImportAndReconcile(realZip, workDir);

        _output.WriteLine($"Manifest: App={report.Manifest?.AppName}, Ver={report.Manifest?.AppVersion}, Db={report.Manifest?.DbName}, Time={report.Manifest?.BackupTime}");
        _output.WriteLine($"WrapperDir={report.HasWrapperDirectory}, Assets={report.AssetCount}, ParsedTables={report.TotalParsedTables}, TotalRows={report.TotalParsedRows}, SingleTenant={report.IsSingleTenantOwned} ({string.Join(",", report.ObservedTenantIds)})");
        Assert.True(report.IsSingleTenantOwned);
        foreach (var rec in report.Reconciliations)
        {
            _output.WriteLine(
                $"[{ (rec.IsMatched ? "MATCH" : "FAIL ") }] {rec.TableName,-28} rows={rec.ParsedRows}/{rec.SqliteRows}" +
                (rec.Sum1Label is null ? "" : $" | {rec.Sum1Label}: {rec.ParsedSum1}=={rec.SqliteSum1}") +
                (rec.Sum2Label is null ? "" : $" | {rec.Sum2Label}: {rec.ParsedSum2}=={rec.SqliteSum2}"));
            Assert.True(rec.IsMatched, $"Reconciliation failed for {rec.TableName}");
        }
        foreach (var note in report.StructuralNotes)
        {
            _output.WriteLine($"Note: {note}");
        }
    }
}
