namespace PoC1.SqliteEfCore;

public sealed class SimGoods
{
    public long Id { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>金额（scale=2，SQLite INTEGER 存分）</summary>
    public decimal SalePrice { get; set; }
    /// <summary>精确数量（scale=3，SQLite INTEGER 存千分之一，避免机械乘 100）</summary>
    public decimal Stock { get; set; }
}

public sealed class SimMember
{
    public long Id { get; set; }
    public string Phone { get; set; } = string.Empty;
    /// <summary>余额（scale=2，SQLite INTEGER 存分）</summary>
    public decimal Balance { get; set; }
}

public sealed class SimOrder
{
    public long Id { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public string RequestNo { get; set; } = string.Empty;
    public long? MemberId { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PayAmount { get; set; }
    public string Status { get; set; } = "PAID";
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<SimOrderDetail> Details { get; set; } = [];
}

public sealed class SimOrderDetail
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public long GoodsId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public sealed class SimRefundIdempotent
{
    public string ReqId { get; set; } = string.Empty;
    public string BizType { get; set; } = string.Empty;
    public string OrderNo { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
