using System;
using System.Windows;

namespace photoboothC;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        LoadSettings();
    }

    private void LoadSettings()
    {
        PhotoBoothOptions options = PhotoBoothSettingsStore.Load();
        EnvSettings envSettings = EnvSettingsStore.Load();

        txtBackendBaseUrl.Text = options.BackendBaseUrl;
        txtDeviceCode.Text = options.DeviceCode;
        txtApiKey.Text = options.ApiKey;
        txtStatusIntervalSeconds.Text = options.StatusUpdateIntervalSeconds.ToString();
        txtAutoCloseAfterMinutes.Text = options.AutoCloseAfterMinutes.ToString();
        txtLiveViewIdleTimeoutMinutes.Text = options.LiveViewIdleTimeoutMinutes.ToString();

        txtStoragePublicUrl.Text = envSettings.StoragePublicUrl;
        txtStorageWebDavBaseUrl.Text = envSettings.StorageWebDavBaseUrl;
        txtStorageWebDavUsername.Text = envSettings.StorageWebDavUsername;
        txtStorageWebDavPassword.Password = envSettings.StorageWebDavPassword;
        txtKestrelHttpUrl.Text = envSettings.KestrelHttpUrl;
        txtPrintJobsApiKey.Password = envSettings.PrintJobsApiKey;
        txtPrintJobsPrinterName.Text = envSettings.PrintJobsPrinterName;
    }

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        if (!Uri.TryCreate(txtBackendBaseUrl.Text.Trim(), UriKind.Absolute, out _))
        {
            MessageBox.Show(this, "Backend URL is invalid.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(txtDeviceCode.Text))
        {
            MessageBox.Show(this, "Device Code is required.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(txtApiKey.Text))
        {
            MessageBox.Show(this, "API Key is required.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(txtStatusIntervalSeconds.Text.Trim(), out int intervalSeconds) || intervalSeconds < 5)
        {
            MessageBox.Show(this, "Status Interval must be at least 5 seconds.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(txtAutoCloseAfterMinutes.Text.Trim(), out int autoCloseMinutes) || autoCloseMinutes < 0)
        {
            MessageBox.Show(this, "Auto Close Time cannot be negative. Use 0 to keep the app running.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(txtLiveViewIdleTimeoutMinutes.Text.Trim(), out int liveViewIdleMinutes) || liveViewIdleMinutes < 0)
        {
            MessageBox.Show(this, "Live View Idle Time cannot be negative. Use 0 to disable sleeping.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!Uri.TryCreate(txtStoragePublicUrl.Text.Trim(), UriKind.Absolute, out _))
        {
            MessageBox.Show(this, "Storage Public URL is invalid.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!Uri.TryCreate(txtStorageWebDavBaseUrl.Text.Trim(), UriKind.Absolute, out _))
        {
            MessageBox.Show(this, "WebDAV Base URL is invalid.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(txtStorageWebDavUsername.Text))
        {
            MessageBox.Show(this, "WebDAV Username is required.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(txtStorageWebDavPassword.Password))
        {
            MessageBox.Show(this, "WebDAV Password is required.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!Uri.TryCreate(txtKestrelHttpUrl.Text.Trim(), UriKind.Absolute, out _))
        {
            MessageBox.Show(this, "Kestrel HTTP URL is invalid.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(txtPrintJobsPrinterName.Text))
        {
            MessageBox.Show(this, "Nhập tên máy in như hiển thị trong Windows.", "Setting", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        PhotoBoothSettingsStore.Save(new PhotoBoothOptions
        {
            BackendBaseUrl = txtBackendBaseUrl.Text,
            DeviceCode = txtDeviceCode.Text,
            ApiKey = txtApiKey.Text,
            StatusUpdateIntervalSeconds = intervalSeconds,
            AutoCloseAfterMinutes = autoCloseMinutes,
            LiveViewIdleTimeoutMinutes = liveViewIdleMinutes
        });

        EnvSettingsStore.Save(new EnvSettings
        {
            StoragePublicUrl = txtStoragePublicUrl.Text,
            StorageWebDavBaseUrl = txtStorageWebDavBaseUrl.Text,
            StorageWebDavUsername = txtStorageWebDavUsername.Text,
            StorageWebDavPassword = txtStorageWebDavPassword.Password,
            KestrelHttpUrl = txtKestrelHttpUrl.Text,
            PrintJobsApiKey = txtPrintJobsApiKey.Password,
            PrintJobsPrinterName = txtPrintJobsPrinterName.Text
        });

        MessageBox.Show(this, "Settings saved. Restart the app to apply all values.", "Setting", MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
