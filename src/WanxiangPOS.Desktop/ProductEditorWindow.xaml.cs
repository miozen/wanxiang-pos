using System.Globalization;
using System.Windows;
using WanxiangPOS.Application.Goods;

namespace WanxiangPOS.Desktop;

public partial class ProductEditorWindow : Window
{
    private readonly IReadOnlyList<ProductBrandView> _brands;
    private readonly IReadOnlyList<ProductCategoryView> _categories;
    private readonly ProductView? _original;

    public ProductEditorWindow(
        IReadOnlyList<ProductBrandView> brands,
        IReadOnlyList<ProductCategoryView> categories,
        ProductView? original)
    {
        InitializeComponent();
        _brands = brands;
        _categories = categories;
        _original = original;

        BrandCombo.ItemsSource = new[] { new ProductBrandView(0, "（无品牌）", null, null, 0) }.Concat(brands).ToList();
        CategoryCombo.ItemsSource = new[] { new ProductCategoryView(0, 0, "（无分类）", null, 0) }.Concat(categories).ToList();

        if (original is null)
        {
            TitleText.Text = "新增商品";
            BrandCombo.SelectedIndex = 0;
            CategoryCombo.SelectedIndex = 0;
            return;
        }

        TitleText.Text = $"编辑商品：{original.Name}";
        BarcodeBox.Text = original.Barcode;
        NameBox.Text = original.Name;
        PurchasePriceBox.Text = original.PurchasePrice.ToString("0.00", CultureInfo.InvariantCulture);
        SalePriceBox.Text = original.SalePrice.ToString("0.00", CultureInfo.InvariantCulture);
        UnitBox.Text = original.Unit ?? string.Empty;
        SizeBox.Text = original.Size ?? string.Empty;
        IsComboCheck.IsChecked = original.IsCombo;
        IsDiscountCheck.IsChecked = original.IsDiscountParticipable;
        BrandCombo.SelectedItem = BrandCombo.ItemsSource.Cast<object>()
            .FirstOrDefault(x => x is ProductBrandView b && b.Id == original.BrandId) ?? BrandCombo.ItemsSource.Cast<object>().First();
        CategoryCombo.SelectedItem = CategoryCombo.ItemsSource.Cast<object>()
            .FirstOrDefault(x => x is ProductCategoryView c && c.Id == original.CategoryId) ?? CategoryCombo.ItemsSource.Cast<object>().First();
    }

    public CreateProductRequest Request => new(
        SelectedBrandId, SelectedCategoryId, BarcodeBox.Text.Trim(), NameBox.Text.Trim(),
        ParseDecimal(PurchasePriceBox.Text), ParseDecimal(SalePriceBox.Text),
        NullIfEmpty(UnitBox.Text), NullIfEmpty(SizeBox.Text), NullIfEmpty(DescriptionBox.Text),
        IsDiscountCheck.IsChecked == true, IsComboCheck.IsChecked == true);

    public UpdateProductRequest UpdateRequest => new(
        SelectedBrandId, SelectedCategoryId, BarcodeBox.Text.Trim(), NameBox.Text.Trim(),
        ParseDecimal(PurchasePriceBox.Text), ParseDecimal(SalePriceBox.Text),
        NullIfEmpty(UnitBox.Text), NullIfEmpty(SizeBox.Text), NullIfEmpty(DescriptionBox.Text),
        IsDiscountCheck.IsChecked == true, IsComboCheck.IsChecked == true,
        _original?.Status ?? "SALE");

    private long? SelectedBrandId =>
        BrandCombo.SelectedItem is ProductBrandView b && b.Id > 0 ? b.Id : null;

    private long? SelectedCategoryId =>
        CategoryCombo.SelectedItem is ProductCategoryView c && c.Id > 0 ? c.Id : null;

    private static decimal ParseDecimal(string text)
        => decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out var value) ? value : 0m;

    private static string? NullIfEmpty(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(BarcodeBox.Text) || string.IsNullOrWhiteSpace(NameBox.Text))
        {
            ErrorText.Text = "条码和名称不能为空。";
            return;
        }

        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}
