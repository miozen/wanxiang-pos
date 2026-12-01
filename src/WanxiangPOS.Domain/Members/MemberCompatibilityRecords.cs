namespace WanxiangPOS.Domain.Members;

/// <summary>
/// P2.4 为完整复刻删除守卫、导入发券、合并与订单依赖创建的最小兼容实体。
/// 这些实体只承载历史数据映射与只读/存在性查询，不代表 P4 充值/权益业务或 P3 收银交易已经实现。
/// </summary>

public sealed class MemberCoupon
{
    public long Id { get; private set; }
    public long MemberId { get; private set; }
    public long RuleId { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public DateTime GetTime { get; private set; }

    private MemberCoupon() { }

    public static MemberCoupon Create(long memberId, long ruleId, DateTime getTime) => new()
    {
        MemberId = memberId,
        RuleId = ruleId,
        Status = "UNUSED",
        GetTime = getTime
    };

    public static MemberCoupon Restore(long id, long memberId, long ruleId, string status, DateTime getTime)
    {
        var coupon = Create(memberId, ruleId, getTime);
        coupon.Id = id;
        coupon.Status = status;
        return coupon;
    }

    public void TransferTo(long memberId) => MemberId = memberId;
}

public sealed class RechargeOrder
{
    public long Id { get; private set; }
    public string OrderNo { get; private set; } = string.Empty;
    public long MemberId { get; private set; }
    public string Type { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public decimal GiftCoupon { get; private set; }
    public decimal RealAmount { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public string? Remark { get; private set; }
    public DateTime CreateTime { get; private set; }

    private RechargeOrder() { }

    public static RechargeOrder Restore(long id, string orderNo, long memberId, string type, decimal amount,
        decimal giftCoupon, decimal realAmount, string status, string? remark, DateTime createTime) => new()
    {
        Id = id,
        OrderNo = orderNo,
        MemberId = memberId,
        Type = type,
        Amount = amount,
        GiftCoupon = giftCoupon,
        RealAmount = realAmount,
        Status = status,
        Remark = remark,
        CreateTime = createTime
    };
}

public sealed class MemberQuantityRight
{
    public long Id { get; private set; }
    public long MemberId { get; private set; }
    public string Status { get; private set; } = string.Empty;

    private MemberQuantityRight() { }

    public static MemberQuantityRight Restore(long id, long memberId, string status) => new()
    {
        Id = id,
        MemberId = memberId,
        Status = status
    };
}

public sealed class MemberAmountRight
{
    public long Id { get; private set; }
    public long MemberId { get; private set; }
    public string Status { get; private set; } = string.Empty;

    private MemberAmountRight() { }

    public static MemberAmountRight Restore(long id, long memberId, string status) => new()
    {
        Id = id,
        MemberId = memberId,
        Status = status
    };
}

public sealed class MemberTargetPlan
{
    public long Id { get; private set; }
    public long MemberId { get; private set; }
    public string Status { get; private set; } = string.Empty;

    private MemberTargetPlan() { }

    public static MemberTargetPlan Restore(long id, long memberId, string status) => new()
    {
        Id = id,
        MemberId = memberId,
        Status = status
    };
}

/// <summary>旧版 oms_order 的最小只读投影，供 Top20 与订单删除守卫使用。</summary>
public sealed class SalesOrder
{
    public long Id { get; private set; }
    public string OrderNo { get; private set; } = string.Empty;
    public long MemberId { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public DateTime CreateTime { get; private set; }

    private SalesOrder() { }

    public static SalesOrder Restore(long id, string orderNo, long memberId, string status, DateTime createTime) => new()
    {
        Id = id,
        OrderNo = orderNo,
        MemberId = memberId,
        Status = status,
        CreateTime = createTime
    };
}

/// <summary>旧版 oms_order_detail 的最小只读投影，供 Top20 使用。</summary>
public sealed class SalesOrderItem
{
    public long Id { get; private set; }
    public string OrderNo { get; private set; } = string.Empty;
    public long GoodsId { get; private set; }
    public string GoodsName { get; private set; } = string.Empty;
    public decimal Quantity { get; private set; }
    public decimal ReturnQuantity { get; private set; }

    private SalesOrderItem() { }

    public static SalesOrderItem Restore(long id, string orderNo, long goodsId, string goodsName, decimal quantity, decimal returnQuantity) => new()
    {
        Id = id,
        OrderNo = orderNo,
        GoodsId = goodsId,
        GoodsName = goodsName,
        Quantity = quantity,
        ReturnQuantity = returnQuantity
    };
}
