using System.Windows;
using System.Windows.Input;

namespace photoboothC;

public partial class PasswordDialog : Window
{
    private const string SettingsPassword = "06072004";

    public PasswordDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => txtPassword.Focus();
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        TryAcceptPassword();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void TxtPassword_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            TryAcceptPassword();
        }
    }

    private void TryAcceptPassword()
    {
        if (txtPassword.Password == SettingsPassword)
        {
            DialogResult = true;
            return;
        }

        txtError.Text = "Sai mật khẩu.";
        txtPassword.Clear();
        txtPassword.Focus();
    }
}
