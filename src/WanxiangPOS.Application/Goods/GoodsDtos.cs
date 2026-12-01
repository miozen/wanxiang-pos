namespace WanxiangPOS.Application.Goods;

public sealed record ProductBrandView(
    long Id,
    string Name,
    string? Logo,
    string? Description,
    int GoodsCount);

public sealed record ProductCategoryView(
    long Id,
    long ParentId,
    string Name,
    string? Icon,
    int GoodsCount);

public sealed record ProductView(
    long Id,
    long? BrandId,
    string? BrandName,
    long? CategoryId,
    string? CategoryName,
    string Barcode,
    string Name,
    string? Unit,
    string? Size,
    decimal PurchasePrice,
    decimal SalePrice,
    decimal Stock,
    string Status,
    bool IsCombo,
    bool IsDiscountParticipable);

public sealed record ProductComboItemView(
    long Id,
    long ComboGoodsId,
    long SubGoodsId,
    string SubGoodsName,
    int SubGoodsQty);

public sealed record LevelPriceView(
    long Id,
    long SkuId,
    string LevelCode,
    decimal MemberPrice,
    decimal MemberCoupon,
    bool CouponEffective);

public sealed record GoodsCatalogView(
    IReadOnlyList<ProductBrandView> Brands,
    IReadOnlyList<ProductCategoryView> Categories,
    IReadOnlyList<ProductView> Products);

public sealed record CreateProductBrandRequest(string Name, string? Logo, string? Description);
public sealed record UpdateProductBrandRequest(string Name, string? Logo, string? Description);
public sealed record CreateProductCategoryRequest(long ParentId, string Name, string? Icon);
public sealed record UpdateProductCategoryRequest(string Name, string? Icon);

public sealed record CreateProductRequest(
    long? BrandId,
    long? CategoryId,
    string Barcode,
    string Name,
    decimal PurchasePrice,
    decimal SalePrice,
    string? Unit,
    string? Size,
    string? Description,
    bool IsDiscountParticipable,
    bool IsCombo);

public sealed record UpdateProductRequest(
    long? BrandId,
    long? CategoryId,
    string Barcode,
    string Name,
    decimal PurchasePrice,
    decimal SalePrice,
    string? Unit,
    string? Size,
    string? Description,
    bool IsDiscountParticipable,
    bool IsCombo,
    string Status);

public sealed record UpsertLevelPriceRequest(string LevelCode, decimal MemberPrice, decimal MemberCoupon);
