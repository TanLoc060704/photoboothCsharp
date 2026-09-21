using System;
using System.IO;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace photoboothC
{
    public partial class MainWindow : Window
    {
        public static MainWindow? Current { get; private set; }

        // ============================================================
        // VARIABLES
        // ============================================================

        private IntPtr cameraRef = IntPtr.Zero;
        private bool isSdkInitialized = false;
        private bool isSessionOpen = false;
        private bool isLiveViewRunning = false;
        private int isStreamingLoopRunning;
        private int isCameraInitializing;
        private int isCameraResetting;
        private readonly object cameraLock = new();
        private readonly ConcurrentDictionary<Guid, WebSocketClient> clients = new();
        private readonly CancellationTokenSource shutdown = new();
        private HttpListener? webSocketServer;
        private long streamedFrameCount;
        private int isCapturePending;
        private int isUploadPending;
        private long captureRequestedAt;
        private readonly EdsObjectEventHandler objectEventHandler;
        private readonly HttpClient apiClient = new() { BaseAddress = ApiBaseUri };
        private readonly Dispatcher cameraDispatcher;
        private readonly Thread cameraThread;
        private readonly object logLock = new();
        private DispatcherTimer? autoCloseTimer;
        private System.Threading.Timer? liveViewIdleTimer;
        private int liveViewIdleTimeoutMinutes;
        private DateTime autoCloseAt;
        private readonly string logFilePath = Path.Combine(
            AppContext.BaseDirectory,
            "logs",
            $"photobooth-{DateTime.Now:yyyyMMdd}.log");

        public MainWindow()
        {
            Current = this;
            objectEventHandler = HandleObjectEvent;
            using var cameraDispatcherReady = new ManualResetEventSlim(false);
            Dispatcher? createdCameraDispatcher = null;
            cameraThread = new Thread(() =>
            {
                createdCameraDispatcher = Dispatcher.CurrentDispatcher;
                cameraDispatcherReady.Set();
                Dispatcher.Run();
            })
            {
                IsBackground = true,
                Name = "Canon EDSDK"
            };
            cameraThread.SetApartmentState(ApartmentState.STA);
            cameraThread.Start();
            cameraDispatcherReady.Wait();
            cameraDispatcher = createdCameraDispatcher!;

            InitializeComponent();
            apiClient.Timeout = TimeSpan.FromSeconds(20);
            Log($"App started. BaseDir={AppContext.BaseDirectory}");
            StartAutoCloseTimer();
            StartLiveViewIdleTimer();
            StartWebSocketServer();
            _ = RunOnCameraThreadAsync(InitCameraAndLiveView);
        }

        // ============================================================
        // WINDOW CLOSED
        // ============================================================

        protected override void OnClosed(EventArgs e)
        {
            if (ReferenceEquals(Current, this))
            {
                Current = null;
            }

            isLiveViewRunning = false;
            autoCloseTimer?.Stop();
            liveViewIdleTimer?.Dispose();
            shutdown.Cancel();
            try { webSocketServer?.Stop(); } catch { }
            foreach (WebSocketClient client in clients.Values)
                client.Dispose();
            clients.Clear();
            apiClient.Dispose();
            try
            {
                cameraDispatcher.Invoke(() =>
                {
                    if (cameraRef != IntPtr.Zero && isSessionOpen)
                    {
                        try
                        {
                            uint evfMode = 0;
                            EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_Mode, 0, sizeof(uint), ref evfMode);
                            EdsCloseSession(cameraRef);
                        }
                        catch { }
                        isSessionOpen = false;
                    }

                    if (cameraRef != IntPtr.Zero)
                    {
                        try { EdsRelease(cameraRef); } catch { }
                        cameraRef = IntPtr.Zero;
                    }

                    if (isSdkInitialized)
                    {
                        try { EdsTerminateSDK(); } catch { }
                        isSdkInitialized = false;
                    }
                });
            }
            catch { }
            cameraDispatcher.BeginInvokeShutdown(DispatcherPriority.Send);

            ScheduleBuildOutputCleanup();
            base.OnClosed(e);
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            var passwordDialog = new PasswordDialog
            {
                Owner = this
            };

            if (passwordDialog.ShowDialog() != true)
            {
                return;
            }

            var settingsWindow = new SettingsWindow
            {
                Owner = this
            };

            if (settingsWindow.ShowDialog() == true)
            {
                Log("Settings saved to photobooth.json. Restart the app to apply all settings.");
                SetUploadStatus("Đã lưu setting. Tắt mở lại app để áp dụng đầy đủ.");
            }
        }

        private void StartAutoCloseTimer()
        {
            PhotoBoothOptions options = PhotoBoothSettingsStore.Load();
            int minutes = Math.Max(0, options.AutoCloseAfterMinutes);
            if (minutes == 0)
            {
                txtAutoCloseCountdown.Text = "OFF";
                Log("Auto close is disabled. Camera host will remain running.");
                return;
            }

            autoCloseAt = DateTime.Now.AddMinutes(minutes);

            autoCloseTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            autoCloseTimer.Tick += (_, _) =>
            {
                UpdateAutoCloseCountdown(minutes);
            };
            autoCloseTimer.Start();
            UpdateAutoCloseCountdown(minutes);
            Log($"Auto close timer started: {minutes} minute(s).");
        }

        private void UpdateAutoCloseCountdown(int configuredMinutes)
        {
            TimeSpan remaining = autoCloseAt - DateTime.Now;
            if (remaining <= TimeSpan.Zero)
            {
                txtAutoCloseCountdown.Text = "00:00";
                autoCloseTimer?.Stop();
                Log($"Auto closing app after {configuredMinutes} minute(s).");
                Close();
                return;
            }

            txtAutoCloseCountdown.Text = $"{(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}";
        }

    }
}
