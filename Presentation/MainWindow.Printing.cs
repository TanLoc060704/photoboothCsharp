using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace photoboothC;

public partial class MainWindow
{
    private DispatcherTimer? printStatusTimer;

    private PrintJobWorker? PrintWorker => (Application.Current as App)?.PrintWorker;

    private void PrintPanel_Loaded(object sender, RoutedEventArgs e)
    {
        if (cmbPrintRotation.Items.Count == 0)
        {
            foreach (int degrees in new[] { 0, 90, 180, 270 })
            {
                cmbPrintRotation.Items.Add(new ComboBoxItem
                {
                    Content = degrees == 0 ? "0° · Giữ nguyên" : $"{degrees}°",
                    Tag = degrees
                });
            }
        }
        cmbPrintRotation.SelectedIndex = 0;
        cmbPrintRotation.SelectedValue = PrintWorker?.PrintRotation ?? 0;
        printStatusTimer ??= new DispatcherTimer(
            TimeSpan.FromSeconds(1), DispatcherPriority.Background,
            (_, _) => RefreshPrintStatus(), Dispatcher);
        RefreshPrintStatus();
        printStatusTimer.Start();
    }

    private void PrintPanel_Unloaded(object sender, RoutedEventArgs e) => printStatusTimer?.Stop();

    private void BtnSavePrintRotation_Click(object sender, RoutedEventArgs e)
    {
        if (PrintWorker is not { } worker || cmbPrintRotation.SelectedValue is not int degrees)
        {
            txtPrintTestStatus.Text = "Chưa thể lưu chiều ảnh in.";
            return;
        }

        try
        {
            worker.SetPrintRotation(degrees);
            txtPrintTestStatus.Text = $"Đã lưu xoay {degrees}° cho {worker.PrinterName}.";
        }
        catch (Exception exception)
        {
            txtPrintTestStatus.Text = $"Lưu chiều ảnh in lỗi · {exception.Message}";
        }
    }

    private void RefreshPrintStatus()
    {
        txtPrintWorkerStatus.Text = $"In tự động · {PrintWorker?.Status ?? "Worker chưa có"}";
    }

    private async void BtnPrintTest_Click(object sender, RoutedEventArgs e)
    {
        if (PrintWorker is not { } worker)
        {
            txtPrintTestStatus.Text = "Worker in chưa có.";
            return;
        }

        var picker = new OpenFileDialog
        {
            Title = "Chọn ảnh để in 1 bản",
            Filter = "Ảnh JPEG, PNG, BMP|*.jpg;*.jpeg;*.png;*.bmp"
        };
        if (picker.ShowDialog(this) != true)
            return;

        btnPrintTest.IsEnabled = false;
        txtPrintTestStatus.Text = "Đang gửi 1 bản in thử…";
        try
        {
            await worker.PrintTestAsync(picker.FileName, shutdown.Token);
            txtPrintTestStatus.Text = "Windows đã nhận lệnh in thử.";
            Log("Print test submitted to Windows.");
        }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            txtPrintTestStatus.Text = $"In thử lỗi · {exception.Message}";
            Log($"Print test failed: {exception.Message}");
        }
        finally
        {
            btnPrintTest.IsEnabled = true;
        }
    }
}
