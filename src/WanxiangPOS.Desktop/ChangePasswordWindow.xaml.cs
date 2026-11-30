using System.Windows;
using WanxiangPOS.Application.System;
using WanxiangPOS.Domain.Shared;

namespace WanxiangPOS.Desktop;

public partial class ChangePasswordWindow : Window
{
    private readonly AuthenticationService _authenticationService;
    private readonly long _userId;

    public ChangePasswordWindow(AuthenticationService authenticationService, long userId, bool forced)
    {
        InitializeComponent();
        _authenticationService = authenticationService;
        _userId = userId;

        HintText.Text = forced
            ? "首次登录或密码重置后必须修改密码，长度 8 到 128 位，并包含大写字母、小写字母和数字。"
            : "新密码长度 8 到 128 位，并包含大写字母、小写字母和数字。";
        CancelButton.Visibility = forced ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = string.Empty;
        var current = CurrentPasswordBox.Password;
        var newPassword = NewPasswordBox.Password;
        var confirm = ConfirmPasswordBox.Password;

        if (!string.Equals(newPassword, confirm, StringComparison.Ordinal))
        {
            ErrorText.Text = "两次输入的新密码不一致。";
            return;
        }

        try
        {
            await _authenticationService.ChangeOwnPasswordAsync(_userId, current, newPassword);
            DialogResult = true;
            Close();
        }
        catch (BusinessException ex)
        {
            ErrorText.Text = ex.Message;
        }
        catch (Exception ex)
        {
            ErrorText.Text = $"修改密码失败：{ex.Message}";
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
