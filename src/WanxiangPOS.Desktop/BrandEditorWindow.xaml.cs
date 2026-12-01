using System.Windows;
using WanxiangPOS.Application.Goods;

namespace WanxiangPOS.Desktop;

public partial class BrandEditorWindow : Window
{
    private readonly ProductBrandView? _original;

    public BrandEditorWindow(ProductBrandView? original)
    {
        InitializeComponent();
        _original = original;
        TitleText.Text = original is null ? "新增品牌" : $"编辑品牌：{original.Name}";
        if (original is not null)
        {
            NameBox.Text = original.Name;
            LogoBox.Text = original.Logo ?? string.Empty;
            DescriptionBox.Text = original.Description ?? string.Empty;
        }
    }

    public CreateProductBrandRequest CreateRequest => new(NameBox.Text.Trim(), NullIfEmpty(LogoBox.Text), NullIfEmpty(DescriptionBox.Text));

    public UpdateProductBrandRequest UpdateRequest => new(NameBox.Text.Trim(), NullIfEmpty(LogoBox.Text), NullIfEmpty(DescriptionBox.Text));

    private static string? NullIfEmpty(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            ErrorText.Text = "品牌名称不能为空。";
            return;
        }

        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}
