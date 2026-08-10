using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace photoboothC
{
    public partial class MainWindow : Window
    {
        // ============================================================
        // CANON EDSDK P/INVOKE
        // ============================================================

        [DllImport("EDSDK.dll", EntryPoint = "EdsInitializeSDK", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsInitializeSDK();

        [DllImport("EDSDK.dll", EntryPoint = "EdsTerminateSDK", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsTerminateSDK();

        [DllImport("EDSDK.dll", EntryPoint = "EdsGetCameraList", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsGetCameraList(out IntPtr outCameraListRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsGetChildCount", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsGetChildCount(IntPtr inRef, out int outNoOfIndices);

        [DllImport("EDSDK.dll", EntryPoint = "EdsGetChildAtIndex", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsGetChildAtIndex(IntPtr inRef, int inNoOfIndices, out IntPtr outRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsOpenSession", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsOpenSession(IntPtr inCameraRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsCloseSession", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsCloseSession(IntPtr inCameraRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsSendCommand", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsSendCommand(IntPtr inCameraRef, uint inCommand, int inParameter);

        [DllImport("EDSDK.dll", EntryPoint = "EdsSetPropertyData", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsSetPropertyData(IntPtr inRef, uint inPropertyID, int inIndex, uint inSize, ref uint inPropertyData);

        [DllImport("EDSDK.dll", EntryPoint = "EdsCreateMemoryStream", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsCreateMemoryStream(uint inBufferSize, out IntPtr outStreamRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsCreateEvfImageRef", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsCreateEvfImageRef(IntPtr inStreamRef, out IntPtr outEvfImageRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsDownloadEvfImage", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsDownloadEvfImage(IntPtr inCameraRef, IntPtr outEvfImageRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsGetPointer", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsGetPointer(IntPtr inStreamRef, out IntPtr outPointer);

        [DllImport("EDSDK.dll", EntryPoint = "EdsGetLength", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsGetLength(IntPtr inStreamRef, out uint outLength);

        [DllImport("EDSDK.dll", EntryPoint = "EdsRelease", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsRelease(IntPtr inRef);

        // ============================================================
        // CANON CONSTANTS (Đã sửa lại chuẩn xác ID của Canon SDK)
        // ============================================================

        private const uint EdsCommand_TakePicture = 0x00000000;
        private const uint EdsPropertyID_Evf_Mode = 0x00000501;
        private const uint EdsPropertyID_Evf_OutputDevice = 0x00000500;

        // ============================================================
        // VARIABLES
        // ============================================================

        private IntPtr cameraRef = IntPtr.Zero;
        private bool isSdkInitialized = false;
        private bool isSessionOpen = false;
        private bool isLiveViewRunning = false;

        public MainWindow()
        {
            InitializeComponent();
            Task.Run(() => InitCameraAndLiveView());
        }

        // ============================================================
        // INITIALIZE CAMERA
        // ============================================================

        private async Task InitCameraAndLiveView()
        {
            try
            {
                uint err = EdsInitializeSDK();
                if (err != 0)
                {
                    SetTitle($"EdsInitializeSDK Error: 0x{err:X8}");
                    return;
                }
                isSdkInitialized = true;

                IntPtr cameraListRef = IntPtr.Zero;
                err = EdsGetCameraList(out cameraListRef);
                if (err != 0 || cameraListRef == IntPtr.Zero)
                {
                    SetTitle($"EdsGetCameraList Error: 0x{err:X8}");
                    return;
                }

                int cameraCount = 0;
                EdsGetChildCount(cameraListRef, out cameraCount);
                if (cameraCount <= 0)
                {
                    SetTitle("Chưa cắm máy ảnh!");
                    EdsRelease(cameraListRef);
                    return;
                }

                err = EdsGetChildAtIndex(cameraListRef, 0, out cameraRef);
                EdsRelease(cameraListRef);

                if (err != 0 || cameraRef == IntPtr.Zero)
                {
                    SetTitle("Không thể lấy tham chiếu máy ảnh!");
                    return;
                }

                err = EdsOpenSession(cameraRef);
                if (err != 0)
                {
                    SetTitle($"EdsOpenSession Error: 0x{err:X8}");
                    return;
                }
                isSessionOpen = true;

                await Task.Delay(500);

                // 1. Cấu hình xuất hình ảnh ra PC (kEdsEvfOutputDevice_PC = 2)
                uint evfOutputDevice = 2;
                EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_OutputDevice, 0, sizeof(uint), ref evfOutputDevice);

                await Task.Delay(300);

                // 2. Bật chế độ Live View (kEdsEvfMode_Enable = 1)
                uint evfMode = 1;
                EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_Mode, 0, sizeof(uint), ref evfMode);

                await Task.Delay(800);

                isLiveViewRunning = true;
                SetTitle("Canon Photobooth - Live View Active 🟢");

                StartStreaming();
            }
            catch (Exception ex)
            {
                SetTitle($"Init Exception: {ex.Message}");
            }
        }

        // ============================================================
        // START LIVE VIEW STREAM (Đã sửa cơ chế tạo bộ đệm an toàn)
        // ============================================================

        private void StartStreaming()
        {
            Task.Run(async () =>
            {
                while (isLiveViewRunning && cameraRef != IntPtr.Zero)
                {
                    IntPtr streamRef = IntPtr.Zero;
                    IntPtr evfImageRef = IntPtr.Zero;

                    try
                    {
                        // Khởi tạo Stream dung lượng 3MB cho mỗi frame riêng biệt
                        if (EdsCreateMemoryStream(3 * 1024 * 1024, out streamRef) == 0)
                        {
                            if (EdsCreateEvfImageRef(streamRef, out evfImageRef) == 0)
                            {
                                uint errDownload = EdsDownloadEvfImage(cameraRef, evfImageRef);
                                if (errDownload == 0)
                                {
                                    IntPtr dataPtr = IntPtr.Zero;
                                    uint length = 0;

                                    EdsGetPointer(streamRef, out dataPtr);
                                    EdsGetLength(streamRef, out length);

                                    if (length > 0 && dataPtr != IntPtr.Zero)
                                    {
                                        byte[] buffer = new byte[length];
                                        Marshal.Copy(dataPtr, buffer, 0, (int)length);

                                        // Đẩy lên luồng WPF UI để render
                                        Dispatcher.Invoke(() =>
                                        {
                                            try
                                            {
                                                using (MemoryStream ms = new MemoryStream(buffer))
                                                {
                                                    BitmapImage bitmap = new BitmapImage();
                                                    bitmap.BeginInit();
                                                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                                                    bitmap.StreamSource = ms;
                                                    bitmap.EndInit();
                                                    bitmap.Freeze();

                                                    imgLiveView.Source = bitmap;
                                                }
                                            }
                                            catch { }
                                        }, DispatcherPriority.Render);
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                    finally
                    {
                        // Giải phóng con trỏ bộ nhớ ngay sau mỗi vòng lặp frame để tránh tràn RAM và crash app
                        if (evfImageRef != IntPtr.Zero)
                        {
                            EdsRelease(evfImageRef);
                        }
                        if (streamRef != IntPtr.Zero)
                        {
                            EdsRelease(streamRef);
                        }
                    }

                    await Task.Delay(33); // Giữ nhịp ~30 FPS ổn định
                }
            });
        }

        // ============================================================
        // CAPTURE PHOTO
        // ============================================================

        private void BtnCapture_Click(object sender, RoutedEventArgs e)
        {
            if (cameraRef == IntPtr.Zero || !isSessionOpen)
            {
                MessageBox.Show("Máy ảnh chưa sẵn sàng!", "Photobooth");
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    uint err = EdsSendCommand(cameraRef, EdsCommand_TakePicture, 0);
                    Dispatcher.Invoke(() =>
                    {
                        if (err == 0)
                        {
                            MessageBox.Show("Chụp ảnh thành công!", "Photobooth");
                        }
                        else
                        {
                            MessageBox.Show($"Chụp thất bại: 0x{err:X8}", "Photobooth");
                        }
                    });
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show($"Capture Exception:\n{ex.Message}", "Photobooth");
                    });
                }
            });
        }

        // ============================================================
        // SET WINDOW TITLE
        // ============================================================

        private void SetTitle(string text)
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    Title = text;
                }));
            }
            catch { }
        }

        // ============================================================
        // WINDOW CLOSED
        // ============================================================

        protected override void OnClosed(EventArgs e)
        {
            isLiveViewRunning = false;
            Thread.Sleep(50);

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

            base.OnClosed(e);
        }
    }
}