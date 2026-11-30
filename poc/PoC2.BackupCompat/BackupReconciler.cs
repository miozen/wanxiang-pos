using System.Globalization;
using Microsoft.Data.Sqlite;

namespace PoC2.BackupCompat;

public sealed record TableReconciliation(
    string TableName,
    int ParsedRows,
    int SqliteRows,
    decimal? ParsedSum1,
    decimal? SqliteSum1,
    string? Sum1Label,
    decimal? ParsedSum2,
    decimal? SqliteSum2,
    string? Sum2Label,
    bool IsMatched);

public sealed record PoC2ImportReport(
    BackupManifest? Manifest,
    bool HasWrapperDirectory,
    int AssetCount,
    int TotalParsedTables,
    int TotalParsedRows,
    IReadOnlyList<string> ObservedTenantIds,
    bool IsSingleTenantOwned,
    IReadOnlyList<TableReconciliation> Reconciliations,
    IReadOnlyList<string> StructuralNotes);

/// <summary>
/// PoC-2 验证用临时 SQLite 导入与对账器（仅代表性核心表，不建立正式全库结构）。
/// </summary>
public static class BackupReconciler
{
    public static PoC2ImportReport ImportAndReconcile(string zipPath, string workDir)
    {
        string extractDir = Path.Combine(workDir, "extracted");
        string sqlitePath = Path.Combine(workDir, "poc2_temp.db");
        if (File.Exists(sqlitePath)) File.Delete(sqlitePath);

        var layout = SafeBackupExtractor.ExtractAndValidate(zipPath, extractDir);
        var parser = new MysqldumpSqlParser();

        var brandRows = new List<Dictionary<string, SqlValue>>();
        var goodsRows = new List<Dictionary<string, SqlValue>>();
        var skuPriceRows = new List<Dictionary<string, SqlValue>>();
        var memberRows = new List<Dictionary<string, SqlValue>>();
        var memberCouponRows = new List<Dictionary<string, SqlValue>>();
        var couponRuleRows = new List<Dictionary<string, SqlValue>>();
        var orderRows = new List<Dictionary<string, SqlValue>>();
        var orderDetailRows = new List<Dictionary<string, SqlValue>>();
        var orderPayRows = new List<Dictionary<string, SqlValue>>();
        var qtyRightRows = new List<Dictionary<string, SqlValue>>();
        var amtRightRows = new List<Dictionary<string, SqlValue>>();
        var targetPlanRows = new List<Dictionary<string, SqlValue>>();
        var observedTenants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var result = parser.ParseFile(layout.SqlFilePath, (table, cols, vals) =>
        {
            // 校验所有包含 tenant_id 列的业务表，确认不存在多租户混杂
            for (int i = 0; i < cols.Count; i++)
            {
                if (string.Equals(cols[i], "tenant_id", StringComparison.OrdinalIgnoreCase) && !vals[i].IsNull)
                {
                    string tVal = vals[i].AsString().Trim();
                    if (!string.IsNullOrEmpty(tVal)) observedTenants.Add(tVal);
                }
            }

            var target = table.ToLowerInvariant() switch
            {
                "gms_brand" => brandRows,
                "gms_goods" => goodsRows,
                "pos_sku_level_price" => skuPriceRows,
                "ums_member" => memberRows,
                "pos_member_coupon" => memberCouponRows,
                "pos_coupon_rule" => couponRuleRows,
                "oms_order" => orderRows,
                "oms_order_detail" => orderDetailRows,
                "oms_order_pay" => orderPayRows,
                "ums_member_quantity_right" => qtyRightRows,
                "ums_member_amount_right" => amtRightRows,
                "ums_member_target_plan" => targetPlanRows,
                _ => null
            };

            if (target is null) return;
            var dict = new Dictionary<string, SqlValue>(cols.Count, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < cols.Count; i++) dict[cols[i]] = vals[i];
            target.Add(dict);
        });

        bool isSingleTenant = observedTenants.Count <= 1;
        if (!isSingleTenant)
        {
            throw new InvalidDataException($"Multi-tenant data detected ({string.Join(", ", observedTenants)}); refusing automatic merge.");
        }

        using var conn = new SqliteConnection($"Data Source={sqlitePath};Pooling=False");
        conn.Open();
        using var tx = conn.BeginTransaction();

        CreateRepresentativeTables(conn, tx);
        InsertBrands(conn, tx, brandRows);
        InsertGoods(conn, tx, goodsRows);
        InsertSkuPrices(conn, tx, skuPriceRows);
        InsertMembers(conn, tx, memberRows);
        InsertCouponRules(conn, tx, couponRuleRows);
        InsertMemberCoupons(conn, tx, memberCouponRows);
        InsertOrders(conn, tx, orderRows);
        InsertOrderDetails(conn, tx, orderDetailRows);
        InsertOrderPays(conn, tx, orderPayRows);
        InsertQtyRights(conn, tx, qtyRightRows);
        InsertAmtRights(conn, tx, amtRightRows);
        InsertTargetPlans(conn, tx, targetPlanRows);

        tx.Commit();

        var reconciliations = new List<TableReconciliation>
        {
            ReconcileSimple(conn, "gms_brand", brandRows),
            ReconcileFixed(conn, "gms_goods", goodsRows, "sale_price", "sale_price_cents", 2, "stock", "stock_milli", 3),
            ReconcileFixed(conn, "pos_sku_level_price", skuPriceRows, "member_price", "member_price_cents", 2, "member_coupon", "member_coupon_cents", 2),
            ReconcileFixed(conn, "ums_member", memberRows, "balance", "balance_cents", 2, "coupon", "coupon_cents", 2),
            ReconcileFixed(conn, "pos_coupon_rule", couponRuleRows, "threshold_amount", "threshold_cents", 2, "discount_amount", "discount_cents", 2),
            ReconcileSimple(conn, "pos_member_coupon", memberCouponRows),
            ReconcileFixed(conn, "oms_order", orderRows, "pay_amount", "pay_amount_cents", 2, "final_sales_amount", "final_sales_cents", 2),
            ReconcileFixed(conn, "oms_order_detail", orderDetailRows, "goods_price", "goods_price_cents", 2, "coupon", "coupon_cents", 2),
            ReconcileFixed(conn, "oms_order_pay", orderPayRows, "pay_amount", "pay_amount_cents", 2, "net_amount", "net_amount_cents", 2),
            ReconcileSimple(conn, "ums_member_quantity_right", qtyRightRows),
            ReconcileFixed(conn, "ums_member_amount_right", amtRightRows, "granted_amount", "granted_cents", 2, "remaining_amount", "remaining_cents", 2),
            ReconcileFixed(conn, "ums_member_target_plan", targetPlanRows, "target_amount", "target_cents", 2, "progress_amount", "progress_cents", 2),
        };

        var notes = new List<string>();
        foreach (var kv in result.Schemas)
        {
            var scale3Cols = kv.Value.Columns.Where(c => c.Scale == 3).Select(c => $"{c.Name}:decimal(*,3)").ToList();
            if (scale3Cols.Count > 0)
            {
                notes.Add($"{kv.Key} scale=3 columns: {string.Join(", ", scale3Cols)}");
            }
        }

        long nullPkOrders = ExecuteScalarInt(conn, "SELECT COUNT(*) FROM poc_oms_order WHERE id IS NULL OR order_no IS NULL;");
        if (nullPkOrders > 0) notes.Add($"WARNING: {nullPkOrders} orders missing id/order_no.");

        return new PoC2ImportReport(
            layout.Manifest,
            layout.HasWrapperDirectory,
            layout.AssetCount,
            result.RowCounts.Count,
            result.RowCounts.Values.Sum(),
            observedTenants.OrderBy(x => x).ToList(),
            isSingleTenant,
            reconciliations,
            notes);
    }

    private static long ToFixed(SqlValue v, int scale)
    {
        if (v.IsNull) return 0L;
        decimal factor = scale == 3 ? 1000m : 100m;
        return checked((long)Math.Round(v.AsDecimal() * factor, 0, MidpointRounding.AwayFromZero));
    }

    private static long? ToNullableFixed(SqlValue v, int scale)
        => v.IsNull ? null : ToFixed(v, scale);

    private static void CreateRepresentativeTables(SqliteConnection conn, SqliteTransaction tx)
    {
        Exec(conn, tx, """
            CREATE TABLE poc_gms_brand (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
            CREATE TABLE poc_gms_goods (id INTEGER PRIMARY KEY, brand_id INTEGER, barcode TEXT, name TEXT NOT NULL, sale_price_cents INTEGER NOT NULL, vip_price_cents INTEGER, stock_milli INTEGER NOT NULL);
            CREATE TABLE poc_pos_sku_level_price (id INTEGER PRIMARY KEY, sku_id INTEGER NOT NULL, level_id TEXT NOT NULL, member_price_cents INTEGER NOT NULL, member_coupon_cents INTEGER NOT NULL);
            CREATE TABLE poc_ums_member (id INTEGER PRIMARY KEY, code TEXT, balance_cents INTEGER NOT NULL, coupon_cents INTEGER NOT NULL, consume_amount_cents INTEGER NOT NULL);
            CREATE TABLE poc_pos_coupon_rule (id INTEGER PRIMARY KEY, name TEXT, threshold_cents INTEGER NOT NULL, discount_cents INTEGER NOT NULL);
            CREATE TABLE poc_pos_member_coupon (id INTEGER PRIMARY KEY, member_id INTEGER NOT NULL, rule_id INTEGER NOT NULL, status TEXT NOT NULL, order_no TEXT);
            CREATE TABLE poc_oms_order (id INTEGER PRIMARY KEY, order_no TEXT NOT NULL, status TEXT, total_amount_cents INTEGER, pay_amount_cents INTEGER, final_sales_cents INTEGER, cost_amount_cents INTEGER, coupon_amount_cents INTEGER, use_voucher_cents INTEGER, manual_discount_cents INTEGER, create_time TEXT);
            CREATE TABLE poc_oms_order_detail (id INTEGER PRIMARY KEY, order_no TEXT NOT NULL, goods_id INTEGER, quantity INTEGER NOT NULL, goods_price_cents INTEGER, coupon_cents INTEGER);
            CREATE TABLE poc_oms_order_pay (id INTEGER PRIMARY KEY, order_no TEXT NOT NULL, pay_method_code TEXT, pay_amount_cents INTEGER, original_amount_cents INTEGER, net_amount_cents INTEGER, change_allocated_cents INTEGER);
            CREATE TABLE poc_ums_member_quantity_right (id INTEGER PRIMARY KEY, member_id INTEGER NOT NULL, goods_id INTEGER NOT NULL, granted_qty INTEGER NOT NULL, remaining_qty INTEGER NOT NULL);
            CREATE TABLE poc_ums_member_amount_right (id INTEGER PRIMARY KEY, member_id INTEGER NOT NULL, granted_cents INTEGER NOT NULL, remaining_cents INTEGER NOT NULL);
            CREATE TABLE poc_ums_member_target_plan (id INTEGER PRIMARY KEY, member_id INTEGER NOT NULL, target_cents INTEGER NOT NULL, progress_cents INTEGER NOT NULL);
            """);
    }

    private static void InsertBrands(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_gms_brand (id, name) VALUES ($id, $name);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pName = cmd.Parameters.Add("$name", SqliteType.Text);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pName.Value = r["name"].AsNullableString() ?? string.Empty;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertGoods(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_gms_goods (id, brand_id, barcode, name, sale_price_cents, vip_price_cents, stock_milli) VALUES ($id,$bid,$bc,$n,$sp,$vp,$st);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pBid = cmd.Parameters.Add("$bid", SqliteType.Integer);
        var pBc = cmd.Parameters.Add("$bc", SqliteType.Text);
        var pN = cmd.Parameters.Add("$n", SqliteType.Text);
        var pSp = cmd.Parameters.Add("$sp", SqliteType.Integer);
        var pVp = cmd.Parameters.Add("$vp", SqliteType.Integer);
        var pSt = cmd.Parameters.Add("$st", SqliteType.Integer);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pBid.Value = (object?)r.GetValueOrDefault("brand_id").AsNullableInt64() ?? DBNull.Value;
            pBc.Value = (object?)r.GetValueOrDefault("barcode").AsNullableString() ?? DBNull.Value;
            pN.Value = r["name"].AsNullableString() ?? string.Empty;
            pSp.Value = ToFixed(r["sale_price"], 2);
            pVp.Value = (object?)ToNullableFixed(r.GetValueOrDefault("vip_price"), 2) ?? DBNull.Value;
            pSt.Value = ToFixed(r.GetValueOrDefault("stock"), 3);
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertSkuPrices(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_pos_sku_level_price (id, sku_id, level_id, member_price_cents, member_coupon_cents) VALUES ($id,$sid,$lid,$mp,$mc);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pSid = cmd.Parameters.Add("$sid", SqliteType.Integer);
        var pLid = cmd.Parameters.Add("$lid", SqliteType.Text);
        var pMp = cmd.Parameters.Add("$mp", SqliteType.Integer);
        var pMc = cmd.Parameters.Add("$mc", SqliteType.Integer);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pSid.Value = r["sku_id"].AsInt64();
            pLid.Value = r["level_id"].AsString();
            pMp.Value = ToFixed(r["member_price"], 2);
            pMc.Value = ToFixed(r["member_coupon"], 2);
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertMembers(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_ums_member (id, code, balance_cents, coupon_cents, consume_amount_cents) VALUES ($id,$code,$b,$c,$ca);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pCode = cmd.Parameters.Add("$code", SqliteType.Text);
        var pB = cmd.Parameters.Add("$b", SqliteType.Integer);
        var pC = cmd.Parameters.Add("$c", SqliteType.Integer);
        var pCa = cmd.Parameters.Add("$ca", SqliteType.Integer);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pCode.Value = (object?)r.GetValueOrDefault("code").AsNullableString() ?? DBNull.Value;
            pB.Value = ToFixed(r.GetValueOrDefault("balance"), 2);
            pC.Value = ToFixed(r.GetValueOrDefault("coupon"), 2);
            pCa.Value = ToFixed(r.GetValueOrDefault("consume_amount"), 2);
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCouponRules(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_pos_coupon_rule (id, name, threshold_cents, discount_cents) VALUES ($id,$n,$t,$d);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pN = cmd.Parameters.Add("$n", SqliteType.Text);
        var pT = cmd.Parameters.Add("$t", SqliteType.Integer);
        var pD = cmd.Parameters.Add("$d", SqliteType.Integer);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pN.Value = (object?)r.GetValueOrDefault("name").AsNullableString() ?? DBNull.Value;
            pT.Value = ToFixed(r["threshold_amount"], 2);
            pD.Value = ToFixed(r["discount_amount"], 2);
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertMemberCoupons(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_pos_member_coupon (id, member_id, rule_id, status, order_no) VALUES ($id,$mid,$rid,$st,$ono);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pMid = cmd.Parameters.Add("$mid", SqliteType.Integer);
        var pRid = cmd.Parameters.Add("$rid", SqliteType.Integer);
        var pSt = cmd.Parameters.Add("$st", SqliteType.Text);
        var pOno = cmd.Parameters.Add("$ono", SqliteType.Text);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pMid.Value = r["member_id"].AsInt64();
            pRid.Value = r["rule_id"].AsInt64();
            pSt.Value = r["status"].AsString();
            pOno.Value = (object?)r.GetValueOrDefault("order_no").AsNullableString() ?? DBNull.Value;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertOrders(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_oms_order (id, order_no, status, total_amount_cents, pay_amount_cents, final_sales_cents, cost_amount_cents, coupon_amount_cents, use_voucher_cents, manual_discount_cents, create_time) VALUES ($id,$ono,$st,$tot,$pay,$fs,$cost,$cpn,$vch,$man,$ct);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pOno = cmd.Parameters.Add("$ono", SqliteType.Text);
        var pSt = cmd.Parameters.Add("$st", SqliteType.Text);
        var pTot = cmd.Parameters.Add("$tot", SqliteType.Integer);
        var pPay = cmd.Parameters.Add("$pay", SqliteType.Integer);
        var pFs = cmd.Parameters.Add("$fs", SqliteType.Integer);
        var pCost = cmd.Parameters.Add("$cost", SqliteType.Integer);
        var pCpn = cmd.Parameters.Add("$cpn", SqliteType.Integer);
        var pVch = cmd.Parameters.Add("$vch", SqliteType.Integer);
        var pMan = cmd.Parameters.Add("$man", SqliteType.Integer);
        var pCt = cmd.Parameters.Add("$ct", SqliteType.Text);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pOno.Value = r["order_no"].AsString();
            pSt.Value = (object?)r.GetValueOrDefault("status").AsNullableString() ?? DBNull.Value;
            pTot.Value = (object?)ToNullableFixed(r.GetValueOrDefault("total_amount"), 2) ?? DBNull.Value;
            pPay.Value = (object?)ToNullableFixed(r.GetValueOrDefault("pay_amount"), 2) ?? DBNull.Value;
            pFs.Value = (object?)ToNullableFixed(r.GetValueOrDefault("final_sales_amount"), 2) ?? DBNull.Value;
            pCost.Value = (object?)ToNullableFixed(r.GetValueOrDefault("cost_amount"), 2) ?? DBNull.Value;
            pCpn.Value = (object?)ToNullableFixed(r.GetValueOrDefault("coupon_amount"), 2) ?? DBNull.Value;
            pVch.Value = (object?)ToNullableFixed(r.GetValueOrDefault("use_voucher_amount"), 2) ?? DBNull.Value;
            pMan.Value = (object?)ToNullableFixed(r.GetValueOrDefault("manual_discount_amount"), 2) ?? DBNull.Value;
            pCt.Value = (object?)r.GetValueOrDefault("create_time").AsNullableString() ?? DBNull.Value;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertOrderDetails(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_oms_order_detail (id, order_no, goods_id, quantity, goods_price_cents, coupon_cents) VALUES ($id,$ono,$gid,$q,$gp,$c);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pOno = cmd.Parameters.Add("$ono", SqliteType.Text);
        var pGid = cmd.Parameters.Add("$gid", SqliteType.Integer);
        var pQ = cmd.Parameters.Add("$q", SqliteType.Integer);
        var pGp = cmd.Parameters.Add("$gp", SqliteType.Integer);
        var pC = cmd.Parameters.Add("$c", SqliteType.Integer);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pOno.Value = r["order_no"].AsString();
            pGid.Value = (object?)r.GetValueOrDefault("goods_id").AsNullableInt64() ?? DBNull.Value;
            pQ.Value = r["quantity"].AsInt64();
            pGp.Value = (object?)ToNullableFixed(r.GetValueOrDefault("goods_price"), 2) ?? DBNull.Value;
            pC.Value = (object?)ToNullableFixed(r.GetValueOrDefault("coupon"), 2) ?? DBNull.Value;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertOrderPays(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_oms_order_pay (id, order_no, pay_method_code, pay_amount_cents, original_amount_cents, net_amount_cents, change_allocated_cents) VALUES ($id,$ono,$pmc,$pa,$oa,$na,$ca);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pOno = cmd.Parameters.Add("$ono", SqliteType.Text);
        var pPmc = cmd.Parameters.Add("$pmc", SqliteType.Text);
        var pPa = cmd.Parameters.Add("$pa", SqliteType.Integer);
        var pOa = cmd.Parameters.Add("$oa", SqliteType.Integer);
        var pNa = cmd.Parameters.Add("$na", SqliteType.Integer);
        var pCa = cmd.Parameters.Add("$ca", SqliteType.Integer);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pOno.Value = r["order_no"].AsString();
            pPmc.Value = (object?)r.GetValueOrDefault("pay_method_code").AsNullableString() ?? DBNull.Value;
            pPa.Value = (object?)ToNullableFixed(r.GetValueOrDefault("pay_amount"), 2) ?? DBNull.Value;
            pOa.Value = (object?)ToNullableFixed(r.GetValueOrDefault("original_amount"), 2) ?? DBNull.Value;
            pNa.Value = (object?)ToNullableFixed(r.GetValueOrDefault("net_amount"), 2) ?? DBNull.Value;
            pCa.Value = (object?)ToNullableFixed(r.GetValueOrDefault("change_allocated"), 2) ?? DBNull.Value;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertQtyRights(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_ums_member_quantity_right (id, member_id, goods_id, granted_qty, remaining_qty) VALUES ($id,$mid,$gid,$gq,$rq);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pMid = cmd.Parameters.Add("$mid", SqliteType.Integer);
        var pGid = cmd.Parameters.Add("$gid", SqliteType.Integer);
        var pGq = cmd.Parameters.Add("$gq", SqliteType.Integer);
        var pRq = cmd.Parameters.Add("$rq", SqliteType.Integer);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pMid.Value = r["member_id"].AsInt64();
            pGid.Value = r["goods_id"].AsInt64();
            pGq.Value = r["granted_quantity"].AsInt64();
            pRq.Value = r["remaining_quantity"].AsInt64();
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertAmtRights(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_ums_member_amount_right (id, member_id, granted_cents, remaining_cents) VALUES ($id,$mid,$ga,$ra);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pMid = cmd.Parameters.Add("$mid", SqliteType.Integer);
        var pGa = cmd.Parameters.Add("$ga", SqliteType.Integer);
        var pRa = cmd.Parameters.Add("$ra", SqliteType.Integer);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pMid.Value = r["member_id"].AsInt64();
            pGa.Value = ToFixed(r["granted_amount"], 2);
            pRa.Value = ToFixed(r["remaining_amount"], 2);
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertTargetPlans(SqliteConnection conn, SqliteTransaction tx, List<Dictionary<string, SqlValue>> rows)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO poc_ums_member_target_plan (id, member_id, target_cents, progress_cents) VALUES ($id,$mid,$ta,$pa);";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);
        var pMid = cmd.Parameters.Add("$mid", SqliteType.Integer);
        var pTa = cmd.Parameters.Add("$ta", SqliteType.Integer);
        var pPa = cmd.Parameters.Add("$pa", SqliteType.Integer);
        foreach (var r in rows)
        {
            pId.Value = r["id"].AsInt64();
            pMid.Value = r["member_id"].AsInt64();
            pTa.Value = ToFixed(r["target_amount"], 2);
            pPa.Value = ToFixed(r["progress_amount"], 2);
            cmd.ExecuteNonQuery();
        }
    }

    private static TableReconciliation ReconcileSimple(SqliteConnection conn, string table, List<Dictionary<string, SqlValue>> parsed)
    {
        int dbCount = (int)ExecuteScalarInt(conn, $"SELECT COUNT(*) FROM poc_{table};");
        return new TableReconciliation(table, parsed.Count, dbCount, null, null, null, null, null, null, parsed.Count == dbCount);
    }

    private static TableReconciliation ReconcileFixed(
        SqliteConnection conn,
        string table,
        List<Dictionary<string, SqlValue>> parsed,
        string srcCol1,
        string dstCol1,
        int scale1,
        string srcCol2,
        string dstCol2,
        int scale2)
    {
        int dbCount = (int)ExecuteScalarInt(conn, $"SELECT COUNT(*) FROM poc_{table};");
        decimal parsedSum1 = parsed.Sum(r => r.TryGetValue(srcCol1, out var v) && !v.IsNull ? v.AsDecimal() : 0m);
        decimal parsedSum2 = parsed.Sum(r => r.TryGetValue(srcCol2, out var v) && !v.IsNull ? v.AsDecimal() : 0m);

        decimal factor1 = scale1 == 3 ? 1000m : 100m;
        decimal factor2 = scale2 == 3 ? 1000m : 100m;
        decimal dbSum1 = ExecuteScalarInt(conn, $"SELECT COALESCE(SUM({dstCol1}), 0) FROM poc_{table};") / factor1;
        decimal dbSum2 = ExecuteScalarInt(conn, $"SELECT COALESCE(SUM({dstCol2}), 0) FROM poc_{table};") / factor2;

        bool match = parsed.Count == dbCount && parsedSum1 == dbSum1 && parsedSum2 == dbSum2;
        return new TableReconciliation(table, parsed.Count, dbCount, parsedSum1, dbSum1, srcCol1, parsedSum2, dbSum2, srcCol2, match);
    }

    private static long ExecuteScalarInt(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static void Exec(SqliteConnection conn, SqliteTransaction tx, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
