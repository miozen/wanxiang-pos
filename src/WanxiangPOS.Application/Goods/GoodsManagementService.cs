using Microsoft.Extensions.Logging;
using WanxiangPOS.Application.Abstractions;
using WanxiangPOS.Application.System;
using WanxiangPOS.Domain.Goods;
using WanxiangPOS.Domain.Shared;
using WanxiangPOS.Domain.System;

namespace WanxiangPOS.Application.Goods;

/// <summary>
/// 商品资料域用例：品牌、分类树、商品档案、组合套餐与会员等级价矩阵。
/// 所有入口先做 Application 层权限校验，界面仅做展示控制。
/// </summary>
public sealed class GoodsManagementService
{
    private readonly IPersistenceSessionFactory _sessionFactory;
    private readonly IWriteCoordinator _writeCoordinator;
    private readonly CurrentUserSession _currentUser;
    private readonly ILogger<GoodsManagementService> _logger;

    public GoodsManagementService(
        IPersistenceSessionFactory sessionFactory,
        IWriteCoordinator writeCoordinator,
        CurrentUserSession currentUser,
        ILogger<GoodsManagementService> logger)
    {
        _sessionFactory = sessionFactory;
        _writeCoordinator = writeCoordinator;
        _currentUser = currentUser;
        _logger = logger;
    }

    // ---------- 查询 ----------

    public Task<GoodsCatalogView> GetCatalogAsync(CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsView);
        return ReadAsync(async session =>
        {
            var brands = await session.ListProductBrandsAsync(ct);
            var categories = await session.ListProductCategoriesAsync(ct);
            var products = await session.ListProductsAsync(ct);

            var brandById = brands.ToDictionary(x => x.Id);
            var categoryById = categories.ToDictionary(x => x.Id);

            var brandViews = brands
                .OrderBy(x => x.Name, StringComparer.Ordinal)
                .Select(b => new ProductBrandView(
                    b.Id, b.Name, b.Logo, b.Description, products.Count(p => p.BrandId == b.Id)))
                .ToList();
            var categoryViews = categories
                .OrderBy(x => x.ParentId).ThenBy(x => x.Name, StringComparer.Ordinal)
                .Select(c => new ProductCategoryView(
                    c.Id, c.ParentId, c.Name, c.Icon, products.Count(p => p.CategoryId == c.Id)))
                .ToList();
            var productViews = products
                .OrderBy(x => x.Barcode, StringComparer.Ordinal)
                .Select(p => new ProductView(
                    p.Id, p.BrandId, p.BrandId.HasValue && brandById.TryGetValue(p.BrandId.Value, out var b) ? b.Name : null,
                    p.CategoryId, p.CategoryId.HasValue && categoryById.TryGetValue(p.CategoryId.Value, out var c) ? c.Name : null,
                    p.Barcode, p.Name, p.Unit, p.Size, p.PurchasePrice, p.SalePrice, p.Stock, p.Status, p.IsCombo, p.IsDiscountParticipable))
                .ToList();

            return new GoodsCatalogView(brandViews, categoryViews, productViews);
        }, ct);
    }

    public Task<List<ProductView>> SearchProductsAsync(string keyword, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsView);
        var term = (keyword ?? string.Empty).Trim();
        return ReadAsync(async session =>
        {
            var products = await session.ListProductsAsync(ct);
            var query = products.AsEnumerable();
            if (term.Length > 0)
            {
                query = query.Where(p =>
                    p.Barcode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (p.Pinyin ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (p.MnemonicCode ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            return query.OrderBy(x => x.Barcode, StringComparer.Ordinal)
                .Select(p => new ProductView(
                    p.Id, p.BrandId, null, p.CategoryId, null, p.Barcode, p.Name, p.Unit, p.Size,
                    p.PurchasePrice, p.SalePrice, p.Stock, p.Status, p.IsCombo, p.IsDiscountParticipable))
                .ToList();
        }, ct);
    }

    public Task<List<ProductComboItemView>> GetComboItemsAsync(long comboGoodsId, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsView);
        return ReadAsync(async session =>
        {
            var combos = await session.ListCombosByGoodsIdAsync(comboGoodsId, ct);
            var products = await session.ListProductsAsync(ct);
            var nameById = products.ToDictionary(x => x.Id, x => x.Name);
            return combos.OrderBy(x => x.SubGoodsId)
                .Select(x => new ProductComboItemView(
                    x.Id, x.ComboGoodsId, x.SubGoodsId,
                    nameById.TryGetValue(x.SubGoodsId, out var name) ? name : "（已删除）", x.SubGoodsQty))
                .ToList();
        }, ct);
    }

    public Task<List<LevelPriceView>> GetLevelPricesAsync(long skuId, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsView);
        return ReadAsync(async session =>
        {
            var prices = await session.ListLevelPricesBySkuAsync(skuId, ct);
            var product = await session.FindProductByIdAsync(skuId, ct);
            var couponEffective = await IsBrandCouponEnabledAsync(session, product?.BrandId, ct);
            return prices.OrderBy(x => x.LevelCode, StringComparer.Ordinal)
                .Select(x => new LevelPriceView(x.Id, x.SkuId, x.LevelCode, x.MemberPrice, x.MemberCoupon, couponEffective))
                .ToList();
        }, ct);
    }

    // ---------- 品牌 ----------

    public Task<long> AddBrandAsync(CreateProductBrandRequest request, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        ArgumentNullException.ThrowIfNull(request);
        var brand = ProductBrand.Create(request.Name, request.Logo, request.Description, DateTime.UtcNow);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                if (await session.FindProductBrandByNameAsync(brand.Name, token) is not null)
                {
                    throw new BusinessException(BizErrorCode.DuplicateBrand, "品牌名称已存在。");
                }

                await session.AddProductBrandAsync(brand, token);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
                _logger.LogInformation("新增商品品牌成功。BrandId={BrandId}, Name={Name}", brand.Id, brand.Name);
                return brand.Id;
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    public Task UpdateBrandAsync(long id, UpdateProductBrandRequest request, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        ArgumentNullException.ThrowIfNull(request);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                var brand = await session.FindProductBrandByIdAsync(id, token)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "品牌不存在。");
                var duplicate = await session.FindProductBrandByNameAsync(request.Name.Trim(), token);
                if (duplicate is not null && duplicate.Id != id)
                {
                    throw new BusinessException(BizErrorCode.DuplicateBrand, "品牌名称已存在。");
                }

                brand.Update(request.Name, request.Logo, request.Description, DateTime.UtcNow);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    public Task RemoveBrandAsync(long id, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                var brand = await session.FindProductBrandByIdAsync(id, token)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "品牌不存在。");
                var products = await session.ListProductsAsync(token);
                if (products.Any(p => p.BrandId == id))
                {
                    throw new BusinessException(BizErrorCode.BrandInUse, "品牌下仍有商品，不能删除。");
                }

                await session.RemoveProductBrandAsync(brand, token);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
                _logger.LogInformation("删除商品品牌成功。BrandId={BrandId}", id);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    // ---------- 分类 ----------

    public Task<long> AddCategoryAsync(CreateProductCategoryRequest request, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        ArgumentNullException.ThrowIfNull(request);
        var category = ProductCategory.Create(request.ParentId, request.Name, request.Icon, DateTime.UtcNow);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                await ValidateParentAsync(session, category.ParentId, token);
                await session.AddProductCategoryAsync(category, token);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
                _logger.LogInformation("新增商品分类成功。CategoryId={CategoryId}, Name={Name}", category.Id, category.Name);
                return category.Id;
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    public Task UpdateCategoryAsync(long id, UpdateProductCategoryRequest request, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        ArgumentNullException.ThrowIfNull(request);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                var category = await session.FindProductCategoryByIdAsync(id, token)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "分类不存在。");
                category.Update(request.Name, request.Icon, DateTime.UtcNow);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    public Task RemoveCategoryAsync(long id, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                var category = await session.FindProductCategoryByIdAsync(id, token)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "分类不存在。");
                var categories = await session.ListProductCategoriesAsync(token);
                if (categories.Any(c => c.ParentId == id))
                {
                    throw new BusinessException(BizErrorCode.CategoryHasChildren, "该分类下仍有子分类，不能删除。");
                }

                var products = await session.ListProductsAsync(token);
                if (products.Any(p => p.CategoryId == id))
                {
                    throw new BusinessException(BizErrorCode.CategoryInUse, "分类下仍有商品，不能删除。");
                }

                await session.RemoveProductCategoryAsync(category, token);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
                _logger.LogInformation("删除商品分类成功。CategoryId={CategoryId}", id);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    // ---------- 商品 ----------

    public Task<long> AddProductAsync(CreateProductRequest request, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        ArgumentNullException.ThrowIfNull(request);
        var product = Product.Create(
            request.BrandId, request.CategoryId, request.Barcode, request.Name,
            request.PurchasePrice, request.SalePrice, request.Unit, request.Size, request.Description,
            request.IsDiscountParticipable, request.IsCombo, DateTime.UtcNow);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                await ValidateProductRefsAsync(session, product, token);
                if (await session.FindProductByBarcodeAsync(product.Barcode, token) is not null)
                {
                    throw new BusinessException(BizErrorCode.DuplicateBarcode, "商品条码已存在。");
                }

                await session.AddProductAsync(product, token);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
                _logger.LogInformation("新增商品成功。ProductId={ProductId}, Barcode={Barcode}", product.Id, product.Barcode);
                return product.Id;
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    public Task UpdateProductAsync(long id, UpdateProductRequest request, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        ArgumentNullException.ThrowIfNull(request);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                var product = await session.FindProductByIdAsync(id, token)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "商品不存在。");
                var duplicate = await session.FindProductByBarcodeAsync(request.Barcode.Trim(), token);
                if (duplicate is not null && duplicate.Id != id)
                {
                    throw new BusinessException(BizErrorCode.DuplicateBarcode, "商品条码已存在。");
                }

                product.Update(
                    request.BrandId, request.CategoryId, request.Barcode, request.Name,
                    request.PurchasePrice, request.SalePrice, pinyin: null, pic: null,
                    request.Unit, request.Size, request.Description,
                    vipPrice: 0m, coupon: 0m, request.IsDiscountParticipable,
                    mnemonicCode: null, request.IsCombo, avgCostPrice: 0m, lastPurchasePrice: 0m,
                    DateTime.UtcNow);
                product.SetStatus(request.Status, DateTime.UtcNow);
                await ValidateProductRefsAsync(session, product, token);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    public Task SetProductStatusAsync(long id, string status, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                var product = await session.FindProductByIdAsync(id, token)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "商品不存在。");
                product.SetStatus(status, DateTime.UtcNow);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    public Task RemoveProductAsync(long id, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                var product = await session.FindProductByIdAsync(id, token)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "商品不存在。");
                var combos = await session.ListProductCombosAsync(token);
                if (combos.Any(c => c.ComboGoodsId == id || c.SubGoodsId == id))
                {
                    throw new BusinessException(BizErrorCode.GoodInUse, "商品被组合套餐引用，不能删除。");
                }

                var levelPrices = await session.ListLevelPricesBySkuAsync(id, token);
                foreach (var price in levelPrices)
                {
                    await session.RemoveLevelPriceAsync(price, token);
                }

                await session.RemoveProductAsync(product, token);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
                _logger.LogInformation("删除商品成功。ProductId={ProductId}", id);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    // ---------- 组合套餐 ----------

    public Task AddComboItemAsync(long comboGoodsId, long subGoodsId, int subGoodsQty, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        var combo = ProductCombo.Create(comboGoodsId, subGoodsId, subGoodsQty, DateTime.UtcNow);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                var comboProduct = await session.FindProductByIdAsync(comboGoodsId, token)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "套餐商品不存在。");
                var subProduct = await session.FindProductByIdAsync(subGoodsId, token)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "子商品不存在。");
                if (!comboProduct.IsCombo)
                {
                    throw new BusinessException(BizErrorCode.InvalidCombo, "主商品未标记为组合套餐。");
                }

                var existing = await session.ListCombosByGoodsIdAsync(comboGoodsId, token);
                if (existing.Any(c => c.SubGoodsId == subGoodsId))
                {
                    throw new BusinessException(BizErrorCode.InvalidCombo, "该子商品已在套餐中。");
                }

                await session.AddProductComboAsync(combo, token);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
                _logger.LogInformation("新增套餐子品成功。ComboGoodsId={ComboGoodsId}, SubGoodsId={SubGoodsId}", comboGoodsId, subGoodsId);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    public Task RemoveComboItemAsync(long comboItemId, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                var item = (await session.ListProductCombosAsync(token)).FirstOrDefault(c => c.Id == comboItemId)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "套餐明细不存在。");
                await session.RemoveProductComboAsync(item, token);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    // ---------- 等级价矩阵 ----------

    public Task UpsertLevelPriceAsync(long skuId, UpsertLevelPriceRequest request, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        ArgumentNullException.ThrowIfNull(request);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                if (await session.FindProductByIdAsync(skuId, token) is null)
                {
                    throw new BusinessException(BizErrorCode.ValidationFailed, "商品不存在。");
                }

                var existing = await session.FindLevelPriceAsync(skuId, request.LevelCode.Trim().ToUpperInvariant(), token);
                if (existing is not null)
                {
                    existing.Update(request.LevelCode, request.MemberPrice, request.MemberCoupon, DateTime.UtcNow);
                }
                else
                {
                    await session.AddLevelPriceAsync(
                        SkuLevelPrice.Create(skuId, request.LevelCode, request.MemberPrice, request.MemberCoupon, DateTime.UtcNow), token);
                }

                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
                _logger.LogInformation("维护等级价成功。SkuId={SkuId}, LevelCode={LevelCode}", skuId, request.LevelCode);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    public Task RemoveLevelPriceAsync(long priceId, CancellationToken ct = default)
    {
        _currentUser.EnsurePermission(PermissionCatalog.GoodsEdit);
        return _writeCoordinator.ExecuteWriteAsync(async token =>
        {
            await using var session = await _sessionFactory.CreateSessionAsync(token);
            await session.BeginTransactionAsync(token);
            try
            {
                var price = (await session.ListSkuLevelPricesAsync(token)).FirstOrDefault(x => x.Id == priceId)
                    ?? throw new BusinessException(BizErrorCode.ValidationFailed, "等级价记录不存在。");
                await session.RemoveLevelPriceAsync(price, token);
                await session.SaveChangesAsync(token);
                await session.CommitAsync(token);
            }
            catch
            {
                await session.RollbackAsync(token);
                throw;
            }
        }, ct);
    }

    // ---------- 辅助 ----------

    /// <summary>D-04：券额是否有效取决于所属品牌定价策略，未配置品牌按关闭处理。</summary>
    private static async Task<bool> IsBrandCouponEnabledAsync(IPersistenceSession session, long? brandId, CancellationToken ct)
    {
        if (brandId is null)
        {
            return false;
        }

        var brand = await session.FindProductBrandByIdAsync(brandId.Value, ct);
        if (brand is null)
        {
            return false;
        }

        var configs = await session.ListBrandConfigsAsync(ct);
        var config = configs.FirstOrDefault(c => c.BrandCode.Equals(brand.Name, StringComparison.OrdinalIgnoreCase));
        return config?.CouponEnabled ?? false;
    }

    private static async Task ValidateParentAsync(IPersistenceSession session, long parentId, CancellationToken ct)
    {
        if (parentId == ProductCategory.RootParentId)
        {
            return;
        }

        if (await session.FindProductCategoryByIdAsync(parentId, ct) is null)
        {
            throw new BusinessException(BizErrorCode.ValidationFailed, "父分类不存在。");
        }
    }

    private static async Task ValidateProductRefsAsync(IPersistenceSession session, Product product, CancellationToken ct)
    {
        if (product.BrandId is not null && await session.FindProductBrandByIdAsync(product.BrandId.Value, ct) is null)
        {
            throw new BusinessException(BizErrorCode.ValidationFailed, "品牌不存在。");
        }

        if (product.CategoryId is not null && await session.FindProductCategoryByIdAsync(product.CategoryId.Value, ct) is null)
        {
            throw new BusinessException(BizErrorCode.ValidationFailed, "分类不存在。");
        }
    }

    private async Task<T> ReadAsync<T>(Func<IPersistenceSession, Task<T>> action, CancellationToken ct)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        return await action(session);
    }
}
