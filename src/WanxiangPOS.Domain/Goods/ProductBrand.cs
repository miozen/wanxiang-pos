using WanxiangPOS.Domain.Shared;

namespace WanxiangPOS.Domain.Goods;

/// <summary>
/// 商品品牌档案（对应旧版 gms_brand，单店去租户）。与 System.BrandConfig 品牌定价策略区分：
/// 本实体描述商品归属的品牌，BrandConfig 描述该品牌的用券定价策略。
/// </summary>
public sealed class ProductBrand
{
    public long Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Logo { get; private set; }
    public string? Description { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private ProductBrand()
    {
    }

    public static ProductBrand Create(string name, string? logo, string? description, DateTime utcNow)
    {
        var brand = new ProductBrand { CreatedAtUtc = utcNow };
        brand.Update(name, logo, description, utcNow);
        return brand;
    }

    /// <summary>为 P6 历史数据导入保留原始主键。</summary>
    public static ProductBrand Restore(long id, string name, string? logo, string? description, DateTime createdAtUtc, DateTime updatedAtUtc)
    {
        var brand = new ProductBrand
        {
            Id = id,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = updatedAtUtc
        };
        brand.Update(name, logo, description, updatedAtUtc);
        brand.Id = id;
        return brand;
    }

    public void Update(string name, string? logo, string? description, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 16)
        {
            throw new BusinessException(BizErrorCode.ValidationFailed, "品牌名称不能为空且不得超过 16 个字符。");
        }

        Name = name.Trim();
        Logo = NormalizeOptional(logo, 255);
        Description = NormalizeOptional(description, 500);
        UpdatedAtUtc = utcNow;
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength
            ? trimmed
            : throw new BusinessException(BizErrorCode.ValidationFailed, $"输入内容不得超过 {maxLength} 个字符。");
    }
}
