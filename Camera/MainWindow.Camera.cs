using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace photoboothC
{
    public partial class MainWindow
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

        [DllImport("EDSDK.dll", EntryPoint = "EdsGetPropertyData", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsGetPropertyData(IntPtr inRef, uint inPropertyID, int inIndex, uint inPropertySize, out uint outPropertyData);

        [DllImport("EDSDK.dll", EntryPoint = "EdsCreateMemoryStream", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsCreateMemoryStream(ulong inBufferSize, out IntPtr outStreamRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsCreateEvfImageRef", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsCreateEvfImageRef(IntPtr inStreamRef, out IntPtr outEvfImageRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsDownloadEvfImage", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsDownloadEvfImage(IntPtr inCameraRef, IntPtr outEvfImageRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsGetPointer", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsGetPointer(IntPtr inStreamRef, out IntPtr outPointer);

        [DllImport("EDSDK.dll", EntryPoint = "EdsGetLength", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsGetLength(IntPtr inStreamRef, out ulong outLength);

        [DllImport("EDSDK.dll", EntryPoint = "EdsRelease", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsRelease(IntPtr inRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsSetObjectEventHandler", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsSetObjectEventHandler(IntPtr inCameraRef, uint inEvent,
            EdsObjectEventHandler inObjectEventHandler, IntPtr inContext);

        [DllImport("EDSDK.dll", EntryPoint = "EdsGetEvent", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsGetEvent();

        [DllImport("EDSDK.dll", EntryPoint = "EdsSetCapacity", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsSetCapacity(IntPtr inCameraRef, EdsCapacity inCapacity);

        [DllImport("EDSDK.dll", EntryPoint = "EdsGetDirectoryItemInfo", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsGetDirectoryItemInfo(IntPtr inDirItemRef, out EdsDirectoryItemInfo outDirItemInfo);

        [DllImport("EDSDK.dll", EntryPoint = "EdsDownload", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsDownload(IntPtr inDirItemRef, ulong inReadSize, IntPtr outStream);

        [DllImport("EDSDK.dll", EntryPoint = "EdsDownloadComplete", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsDownloadComplete(IntPtr inDirItemRef);

        [DllImport("EDSDK.dll", EntryPoint = "EdsDownloadCancel", CallingConvention = CallingConvention.StdCall)]
        public static extern uint EdsDownloadCancel(IntPtr inDirItemRef);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        public delegate uint EdsObjectEventHandler(uint inEvent, IntPtr inRef, IntPtr inContext);

        [StructLayout(LayoutKind.Sequential)]
        public struct EdsCapacity
        {
            public int NumberOfFreeClusters;
            public int BytesPerSector;
            public int Reset;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        public struct EdsDirectoryItemInfo
        {
            public ulong Size;
            public int IsFolder;
            public uint GroupId;
            public uint Option;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string FileName;
            public uint Format;
            public uint DateTime;
        }

        // ============================================================
        // CANON CONSTANTS (Đã sửa lại chuẩn xác ID của Canon SDK)
        // ============================================================

        private const uint EdsCommand_TakePicture = 0x00000000;
        private const uint EdsCommand_PressShutterButton = 0x00000004;
        private const int EdsShutterButton_Off = 0x00000000;
        private const int EdsShutterButton_Halfway = 0x00000001;
        private const int EdsShutterButton_Halfway_NonAF = 0x00010001;
        private const int EdsShutterButton_Completely = 0x00000003;
        private const int EdsShutterButton_Completely_NonAF = 0x00010003;
        private const uint EdsPropertyID_Evf_Mode = 0x00000501;
        private const uint EdsPropertyID_Evf_OutputDevice = 0x00000500;
        private const uint EdsPropertyID_SaveTo = 0x0000000B;
        private const uint EdsSaveTo_Host = 2;
        private const uint EdsObjectEvent_All = 0x00000200;
        private const uint EdsObjectEvent_DirItemRequestTransfer = 0x00000208;
        private const uint EdsError_TakePictureAfNg = 0x00008D01;
        private const uint EdsError_TakePictureSpecialMovieModeNg = 0x00008D0C;
        private const int LiveViewWebSocketFrameDelayMs = 33; // ~30 FPS. Use 16 for ~60 FPS if the camera/USB can keep up.
        private const int LiveViewCaptureEventPollDelayMs = 10;
        private const int LocalPreviewIntervalMs = 200; // Keep WPF preview lighter; WebSocket still receives frames faster.
        private const int LiveViewReconnectErrorThreshold = 150;
        private const int CameraReconnectDelayMs = 1500;
        private const int CameraReconnectRetryCount = 10;
        private static readonly byte[] CapturedImageHeader = Encoding.ASCII.GetBytes("CAPTURE:");
        private const string PhotoUrlMessagePrefix = "PHOTO_URL:";
        private static readonly Uri ApiBaseUri = new("http://localhost:5000/");

        private void StartLiveViewIdleTimer()
        {
            liveViewIdleTimeoutMinutes = Math.Max(0,
                PhotoBoothSettingsStore.Load().LiveViewIdleTimeoutMinutes);
            liveViewIdleTimer = new System.Threading.Timer(
                _ => _ = SleepLiveViewAfterIdleAsync(), null,
                Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            ResetLiveViewIdleTimer("application start");
        }

        private void ResetLiveViewIdleTimer(string reason)
        {
            if (liveViewIdleTimeoutMinutes <= 0 || shutdown.IsCancellationRequested)
                return;

            liveViewIdleTimer?.Change(
                TimeSpan.FromMinutes(liveViewIdleTimeoutMinutes), Timeout.InfiniteTimeSpan);
            Log($"Live View idle timer reset. reason={reason}, minutes={liveViewIdleTimeoutMinutes}");
        }

        private Task SleepLiveViewAfterIdleAsync()
        {
            return RunOnCameraThreadAsync(async () =>
            {
                if (Volatile.Read(ref isCapturePending) != 0 || Volatile.Read(ref isUploadPending) != 0 ||
                    Volatile.Read(ref isCameraResetting) != 0)
                {
                    ResetLiveViewIdleTimer("camera is busy");
                    return;
                }

                if (!isSessionOpen || cameraRef == IntPtr.Zero || !isLiveViewRunning)
                    return;

                Log("Live View idle timeout reached; sleeping EVF while keeping the camera session open.");
                isLiveViewRunning = false;
                for (int i = 0; i < 40 && Volatile.Read(ref isStreamingLoopRunning) != 0; i++)
                    await Task.Delay(50, shutdown.Token);

                if (Volatile.Read(ref isStreamingLoopRunning) != 0)
                {
                    Log("Live View sleep skipped because the streaming loop did not stop.");
                    ResetLiveViewIdleTimer("streaming loop still stopping");
                    return;
                }

                lock (cameraLock)
                {
                    uint outputErr = EdsGetPropertyData(cameraRef, EdsPropertyID_Evf_OutputDevice, 0,
                        sizeof(uint), out uint evfOutputDevice);
                    if (outputErr == 0)
                    {
                        evfOutputDevice &= ~2u; // Remove PC output only; keep the USB session open.
                        outputErr = EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_OutputDevice, 0,
                            sizeof(uint), ref evfOutputDevice);
                    }
                    Log($"SleepLiveView set Evf_OutputDevice without PC result=0x{outputErr:X8}");

                    uint evfMode = 0;
                    uint modeErr = EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_Mode, 0,
                        sizeof(uint), ref evfMode);
                    Log($"SleepLiveView set Evf_Mode=0 result=0x{modeErr:X8}");
                }

                SetTitle("Canon Photobooth - Live View đang ngủ, USB vẫn kết nối");
                SetUploadStatus("Live View đã ngủ do không hoạt động. Camera vẫn kết nối và sẽ tự bật lại.");
            });
        }

        private Task RunOnCameraThreadAsync(Action action)
        {
            if (cameraDispatcher.CheckAccess())
            {
                action();
                return Task.CompletedTask;
            }

            return cameraDispatcher.InvokeAsync(action).Task;
        }

        private Task RunOnCameraThreadAsync(Func<Task> action)
        {
            if (cameraDispatcher.CheckAccess())
            {
                return action();
            }

            return cameraDispatcher.InvokeAsync(action).Task.Unwrap();
        }

        private uint HandleObjectEvent(uint inEvent, IntPtr inRef, IntPtr inContext)
        {
            Log($"Canon object event: event=0x{inEvent:X8}, ref=0x{inRef.ToInt64():X}");
            if (inRef == IntPtr.Zero) return 0;

            try
            {
                if (inEvent == EdsObjectEvent_DirItemRequestTransfer)
                {
                    Log("Canon event DirItemRequestTransfer received. Starting download.");
                    DownloadCapturedImage(inRef);
                }
                else
                {
                    Log($"Canon object event ignored: 0x{inEvent:X8}");
                }
            }
            catch (Exception ex)
            {
                Log($"Download captured image exception: {ex}");
                SetTitle($"Download captured image exception: {ex.Message}");
            }
            finally
            {
                EdsRelease(inRef);
            }

            return 0;
        }

        private void DownloadCapturedImage(IntPtr directoryItemRef)
        {
            IntPtr streamRef = IntPtr.Zero;
            long downloadStartedAt = Environment.TickCount64;
            long requestedAt = Interlocked.Read(ref captureRequestedAt);
            Log($"DownloadCapturedImage begin. requestedAt={requestedAt}");

            lock (cameraLock)
            {
                uint err = EdsGetDirectoryItemInfo(directoryItemRef, out EdsDirectoryItemInfo info);
                Log($"EdsGetDirectoryItemInfo result=0x{err:X8}, file={info.FileName}, size={info.Size}");
                if (err != 0)
                {
                    Interlocked.Exchange(ref isCapturePending, 0);
                    SetTitle($"EdsGetDirectoryItemInfo Error: 0x{err:X8}");
                    return;
                }

                string extension = Path.GetExtension(info.FileName);
                if (!extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
                    !extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                {
                    EdsDownloadCancel(directoryItemRef);
                    Interlocked.Exchange(ref isCapturePending, 0);
                    SetTitle($"Bỏ qua file không phải JPEG: {info.FileName}");
                    return;
                }

                err = EdsCreateMemoryStream(info.Size, out streamRef);
                if (err != 0)
                {
                    Interlocked.Exchange(ref isCapturePending, 0);
                    SetTitle($"Create capture stream Error: 0x{err:X8}");
                    return;
                }

                try
                {
                    err = EdsDownload(directoryItemRef, info.Size, streamRef);
                    Log($"EdsDownload result=0x{err:X8}, file={info.FileName}");
                    if (err != 0)
                    {
                        Interlocked.Exchange(ref isCapturePending, 0);
                        SetTitle($"EdsDownload photo Error: 0x{err:X8}");
                        return;
                    }

                    err = EdsDownloadComplete(directoryItemRef);
                    Log($"EdsDownloadComplete result=0x{err:X8}, file={info.FileName}");
                    if (err != 0)
                    {
                        Interlocked.Exchange(ref isCapturePending, 0);
                        SetTitle($"EdsDownloadComplete Error: 0x{err:X8}");
                        return;
                    }

                    err = EdsGetPointer(streamRef, out IntPtr dataPtr);
                    Log($"EdsGetPointer result=0x{err:X8}, ptr=0x{dataPtr.ToInt64():X}, size={info.Size}");
                    if (err != 0 || dataPtr == IntPtr.Zero || info.Size > int.MaxValue)
                    {
                        Interlocked.Exchange(ref isCapturePending, 0);
                        SetTitle($"Get captured image buffer Error: 0x{err:X8}");
                        return;
                    }

                    byte[] photo = new byte[(int)info.Size];
                    Marshal.Copy(dataPtr, photo, 0, photo.Length);
                    Log($"Photo copied from Canon memory. bytes={photo.Length}, file={info.FileName}");
                    BroadcastCapturedImage(photo);
                    Log($"Captured image broadcast to frontend before NAS upload. file={info.FileName}");
                    Interlocked.Exchange(ref isUploadPending, 1);
                    Interlocked.Exchange(ref isCapturePending, 0);
                    _ = UploadAndBroadcastPhotoAsync(photo, info.FileName, requestedAt, downloadStartedAt);

                    long completedAt = Environment.TickCount64;
                    long cameraWaitMs = requestedAt > 0
                        ? Math.Max(0, downloadStartedAt - requestedAt)
                        : 0;
                    long downloadMs = completedAt - downloadStartedAt;
                    SetTitle($"Đã xếp hàng gửi {info.FileName} ({photo.Length / 1024:N0} KB) | " +
                        $"Camera: {cameraWaitMs} ms | USB + copy: {downloadMs} ms");
                }
                finally
                {
                    if (streamRef != IntPtr.Zero) EdsRelease(streamRef);
                }
            }
        }

        private void RenderPreview(byte[] jpegBuffer)
        {
            // BeginInvoke để vòng lấy frame không phải chờ UI render.
            Dispatcher.BeginInvoke(() =>
            {
                try
                {
                    using var stream = new MemoryStream(jpegBuffer, writable: false);
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    imgLiveView.Source = bitmap;
                }
                catch (Exception ex)
                {
                    SetTitle($"Render Live View Error: {ex.Message}");
                }
            }, DispatcherPriority.Render);
        }

        private void ReleaseCameraSession()
        {
            if (cameraRef != IntPtr.Zero && isSessionOpen)
            {
                try
                {
                    uint evfMode = 0;
                    uint evfErr = EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_Mode, 0,
                        sizeof(uint), ref evfMode);
                    Log($"ReleaseCameraSession EdsSetPropertyData Evf_Mode=0 result=0x{evfErr:X8}");
                }
                catch (Exception ex)
                {
                    Log($"ReleaseCameraSession disable EVF exception: {ex.Message}");
                }

                try
                {
                    uint closeErr = EdsCloseSession(cameraRef);
                    Log($"ReleaseCameraSession EdsCloseSession result=0x{closeErr:X8}");
                }
                catch (Exception ex)
                {
                    Log($"ReleaseCameraSession close exception: {ex.Message}");
                }

                isSessionOpen = false;
            }

            if (cameraRef != IntPtr.Zero)
            {
                try
                {
                    uint releaseErr = EdsRelease(cameraRef);
                    Log($"ReleaseCameraSession EdsRelease camera result=0x{releaseErr:X8}");
                }
                catch (Exception ex)
                {
                    Log($"ReleaseCameraSession release exception: {ex.Message}");
                }

                cameraRef = IntPtr.Zero;
            }
        }

        // ============================================================
        // INITIALIZE CAMERA
        // ============================================================

        private async Task InitCameraAndLiveView()
        {
            if (Interlocked.CompareExchange(ref isCameraInitializing, 1, 0) != 0)
            {
                Log("InitCameraAndLiveView skipped: init already running.");
                return;
            }

            try
            {
                Log("InitCameraAndLiveView begin.");
                SetUploadStatus("Đang kết nối camera...");
                lock (cameraLock)
                {
                    ReleaseCameraSession();
                }

                uint err = 0;
                if (!isSdkInitialized)
                {
                    err = EdsInitializeSDK();
                    Log($"EdsInitializeSDK result=0x{err:X8}");
                    if (err != 0)
                    {
                        SetTitle($"EdsInitializeSDK Error: 0x{err:X8}");
                        return;
                    }
                    isSdkInitialized = true;
                }
                else
                {
                    Log("EdsInitializeSDK skipped: Canon SDK already initialized.");
                }

                IntPtr cameraListRef = IntPtr.Zero;
                err = EdsGetCameraList(out cameraListRef);
                Log($"EdsGetCameraList result=0x{err:X8}, ref=0x{cameraListRef.ToInt64():X}");
                if (err != 0 || cameraListRef == IntPtr.Zero)
                {
                    SetTitle($"EdsGetCameraList Error: 0x{err:X8}");
                    SetUploadStatus("Không thể quét camera. Đang chờ kết nối lại...");
                    return;
                }

                int cameraCount = 0;
                err = EdsGetChildCount(cameraListRef, out cameraCount);
                Log($"EdsGetChildCount result=0x{err:X8}, count={cameraCount}");
                if (cameraCount <= 0)
                {
                    SetTitle("Chưa cắm máy ảnh!");
                    SetUploadStatus("Chưa thấy camera. Bật/cắm lại camera rồi app sẽ thử kết nối lại.");
                    EdsRelease(cameraListRef);
                    return;
                }

                err = EdsGetChildAtIndex(cameraListRef, 0, out cameraRef);
                Log($"EdsGetChildAtIndex result=0x{err:X8}, cameraRef=0x{cameraRef.ToInt64():X}");
                EdsRelease(cameraListRef);

                if (err != 0 || cameraRef == IntPtr.Zero)
                {
                    SetTitle("Không thể lấy tham chiếu máy ảnh!");
                    return;
                }

                err = EdsOpenSession(cameraRef);
                Log($"EdsOpenSession result=0x{err:X8}");
                if (err != 0)
                {
                    SetTitle($"EdsOpenSession Error: 0x{err:X8}");
                    SetUploadStatus("Mở session camera thất bại. Đang chờ kết nối lại...");
                    lock (cameraLock)
                    {
                        ReleaseCameraSession();
                    }
                    return;
                }
                isSessionOpen = true;

                err = EdsSetObjectEventHandler(cameraRef, EdsObjectEvent_All,
                    objectEventHandler, IntPtr.Zero);
                Log($"EdsSetObjectEventHandler result=0x{err:X8}");
                if (err != 0)
                {
                    SetTitle($"EdsSetObjectEventHandler Error: 0x{err:X8}");
                    return;
                }

                // Host buộc camera phát DirItemRequestTransfer để backend tải ảnh ngay.
                uint saveTo = EdsSaveTo_Host;
                err = EdsSetPropertyData(cameraRef, EdsPropertyID_SaveTo, 0,
                    sizeof(uint), ref saveTo);
                Log($"Init EdsSetPropertyData SaveTo=Host result=0x{err:X8}");
                if (err != 0)
                {
                    SetTitle($"Set SaveTo Error: 0x{err:X8}");
                    return;
                }

                err = EdsSetCapacity(cameraRef, new EdsCapacity
                {
                    NumberOfFreeClusters = int.MaxValue,
                    BytesPerSector = 0x1000,
                    Reset = 1
                });
                Log($"Init EdsSetCapacity result=0x{err:X8}");
                if (err != 0)
                {
                    SetTitle($"EdsSetCapacity Error: 0x{err:X8}");
                    return;
                }

                await Task.Delay(500);

                // Một số body cũ cần Evf_Mode; body mới có thể không hỗ trợ ghi property này.
                // Vì vậy đây chỉ là bước tương thích, không được dùng lỗi của nó để dừng Live View.
                uint evfMode = 1;
                uint evfModeErr = EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_Mode, 0,
                    sizeof(uint), ref evfMode);
                Log($"Init EdsSetPropertyData Evf_Mode=1 result=0x{evfModeErr:X8}");

                await Task.Delay(300);

                // Evf_OutputDevice = PC mới là thao tác thực sự khởi động EVF stream.
                // Giữ nguyên output hiện có (ví dụ màn hình camera) và bổ sung output PC.
                err = EdsGetPropertyData(cameraRef, EdsPropertyID_Evf_OutputDevice, 0,
                    sizeof(uint), out uint evfOutputDevice);
                Log($"Init EdsGetPropertyData Evf_OutputDevice result=0x{err:X8}, value=0x{evfOutputDevice:X8}");
                if (err != 0)
                {
                    SetTitle($"Get Evf_OutputDevice Error: 0x{err:X8}");
                    return;
                }

                evfOutputDevice |= 2; // kEdsEvfOutputDevice_PC
                err = EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_OutputDevice, 0,
                    sizeof(uint), ref evfOutputDevice);
                Log($"Init EdsSetPropertyData Evf_OutputDevice|PC result=0x{err:X8}, value=0x{evfOutputDevice:X8}");
                if (err != 0)
                {
                    SetTitle($"Set Evf_OutputDevice Error: 0x{err:X8}");
                    return;
                }

                await Task.Delay(800);

                isLiveViewRunning = true;
                SetTitle(evfModeErr == 0
                    ? "Canon Photobooth - Đang chờ frame Live View..."
                    : $"Đang chờ Live View (Evf_Mode optional: 0x{evfModeErr:X8})...");

                StartStreaming();
                ResetLiveViewIdleTimer("camera initialized");
                SetUploadStatus("Camera đã kết nối, Live View đang khởi động.");
            }
            catch (Exception ex)
            {
                Log($"InitCameraAndLiveView exception: {ex}");
                SetTitle($"Init Exception: {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref isCameraInitializing, 0);
            }
        }

        // ============================================================
        // START LIVE VIEW STREAM (Đã sửa cơ chế tạo bộ đệm an toàn)
        // ============================================================

        private void StartStreaming()
        {
            if (Interlocked.CompareExchange(ref isStreamingLoopRunning, 1, 0) != 0)
            {
                Log("StartStreaming skipped: streaming loop already running.");
                return;
            }

            _ = RunOnCameraThreadAsync(async () =>
            {
                int consecutiveErrors = 0;
                long lastLocalPreviewAt = 0;
                bool shouldReconnect = false;
                try
                {
                    while (isLiveViewRunning && cameraRef != IntPtr.Zero)
                    {
                        IntPtr streamRef = IntPtr.Zero;
                        IntPtr evfImageRef = IntPtr.Zero;

                        try
                        {
                            lock (cameraLock)
                            {
                                // Session được mở trên worker thread không có Windows message loop.
                                // Chủ động dispatch callback object event (ảnh vừa chụp) qua EdsGetEvent.
                                uint eventErr = EdsGetEvent();
                                if (eventErr != 0 && ++consecutiveErrors % 90 == 0)
                                    SetTitle($"EdsGetEvent Error: 0x{eventErr:X8}");

                                // Tạm dừng EVF khi camera đang tạo/tải ảnh chụp để nhường băng thông USB.
                                if (Volatile.Read(ref isCapturePending) == 0)
                                {
                                    // Khởi tạo Stream dung lượng 3MB cho mỗi frame riêng biệt
                                    uint streamErr = EdsCreateMemoryStream(3 * 1024 * 1024, out streamRef);
                                    if (streamErr == 0)
                                    {
                                        uint imageErr = EdsCreateEvfImageRef(streamRef, out evfImageRef);
                                        if (imageErr == 0)
                                        {
                                            uint errDownload = EdsDownloadEvfImage(cameraRef, evfImageRef);
                                            if (errDownload == 0)
                                            {
                                                EdsGetPointer(streamRef, out IntPtr dataPtr);
                                                EdsGetLength(streamRef, out ulong length);
                                                if (length > 0 && length <= int.MaxValue && dataPtr != IntPtr.Zero)
                                                {
                                                    byte[] buffer = new byte[(int)length];
                                                    Marshal.Copy(dataPtr, buffer, 0, (int)length);

                                                    long now = Environment.TickCount64;
                                                    if (now - lastLocalPreviewAt >= LocalPreviewIntervalMs)
                                                    {
                                                        RenderPreview(buffer);
                                                        lastLocalPreviewAt = now;
                                                    }
                                                    BroadcastFrame(buffer);
                                                    consecutiveErrors = 0;
                                                    long frameNumber = Interlocked.Increment(ref streamedFrameCount);
                                                    if (frameNumber == 1)
                                                        SetTitle("Canon Photobooth - Live View streaming");
                                                }
                                            }
                                            else if (++consecutiveErrors % 90 == 0)
                                                SetTitle($"EdsDownloadEvfImage Error: 0x{errDownload:X8}");
                                        }
                                        else if (++consecutiveErrors % 90 == 0)
                                            SetTitle($"EdsCreateEvfImageRef Error: 0x{imageErr:X8}");
                                    }
                                    else if (++consecutiveErrors % 90 == 0)
                                        SetTitle($"EdsCreateMemoryStream Error: 0x{streamErr:X8}");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            if (++consecutiveErrors % 90 == 0)
                                SetTitle($"Live View Exception: {ex.Message}");
                        }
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

                        if (consecutiveErrors >= LiveViewReconnectErrorThreshold &&
                            Volatile.Read(ref isCapturePending) == 0)
                        {
                            Log($"Live View reached reconnect threshold. errors={consecutiveErrors}");
                            SetTitle("Mất kết nối Live View, đang kết nối lại camera...");
                            SetUploadStatus("Camera có thể vừa ngủ hoặc mất USB. App đang tự kết nối lại...");
                            isLiveViewRunning = false;
                            shouldReconnect = true;
                            break;
                        }

                        // Khi chụp, poll object event nhanh để bắt đầu tải file ngay khi Canon báo sẵn sàng.
                        await Task.Delay(Volatile.Read(ref isCapturePending) == 1
                            ? LiveViewCaptureEventPollDelayMs
                            : LiveViewWebSocketFrameDelayMs);
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref isStreamingLoopRunning, 0);
                    Log("Streaming loop stopped.");
                }

                if (shouldReconnect && !shutdown.IsCancellationRequested)
                {
                    await ReconnectCameraAfterDisconnectAsync("live view consecutive errors");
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
                SetUploadStatus("Máy ảnh chưa sẵn sàng. Đang thử kết nối lại...");
                _ = ReconnectCameraAfterDisconnectAsync("capture clicked without open session");
                MessageBox.Show("Máy ảnh chưa sẵn sàng, app đang thử kết nối lại.", "Photobooth");
                return;
            }

            if (Volatile.Read(ref isCameraResetting) != 0)
            {
                SetUploadStatus("Camera đang reset session sau ảnh trước, chờ một chút rồi chụp tiếp.");
                return;
            }

            SetCaptureButtonEnabled(false);
            SetUploadStatus("Đang chụp ảnh và chờ upload API...");
            _ = CapturePhotoAsync();
        }

        private void BtnRestartLiveView_Click(object sender, RoutedEventArgs e)
        {
            _ = RestartLiveViewAsync("manual button");
        }

        private Task CapturePhotoAsync(bool showResult = false)
        {
            return RunOnCameraThreadAsync(() =>
            {
                try
                {
                    ResetLiveViewIdleTimer("capture requested");
                    Log($"Capture requested. capturePending={Volatile.Read(ref isCapturePending)}, uploadPending={Volatile.Read(ref isUploadPending)}");
                    if (Interlocked.CompareExchange(ref isCapturePending, 1, 0) != 0)
                    {
                        Log("Capture skipped: previous capture still pending.");
                        SetCaptureButtonEnabled(Volatile.Read(ref isUploadPending) == 0);
                        SetUploadStatus("Bỏ qua lệnh chụp mới vì ảnh trước vẫn đang xử lý.");
                        return;
                    }

                    if (Volatile.Read(ref isUploadPending) != 0)
                    {
                        Log("Capture skipped: upload still pending.");
                        Interlocked.Exchange(ref isCapturePending, 0);
                        SetCaptureButtonEnabled(false);
                        SetUploadStatus("Bỏ qua lệnh chụp mới vì ảnh trước vẫn đang upload lên NAS.");
                        return;
                    }

                    long requestedAt = Environment.TickCount64;
                    Interlocked.Exchange(ref captureRequestedAt, requestedAt);
                    Log($"Capture begin. requestedAt={requestedAt}");
                    uint err = 1;
                    lock (cameraLock)
                    {
                        if (cameraRef != IntPtr.Zero && isSessionOpen)
                        {
                            uint prepareErr = PrepareCameraForHostCapture();
                            Log($"PrepareCameraForHostCapture result=0x{prepareErr:X8}");
                            if (prepareErr != 0)
                            {
                                err = prepareErr;
                                SetTitle($"Prepare capture Error: 0x{prepareErr:X8}");
                            }
                            else
                            {
                                uint offBeforeErr = EdsSendCommand(cameraRef,
                                    EdsCommand_PressShutterButton,
                                    EdsShutterButton_Off);
                                Log($"EdsSendCommand Off before capture result=0x{offBeforeErr:X8}");
                                Thread.Sleep(150);

                                uint halfwayErr = EdsSendCommand(cameraRef,
                                    EdsCommand_PressShutterButton,
                                    EdsShutterButton_Halfway_NonAF);
                                Log($"EdsSendCommand Halfway_NonAF result=0x{halfwayErr:X8}");
                                Thread.Sleep(150);

                                err = halfwayErr != 0
                                    ? halfwayErr
                                    : EdsSendCommand(cameraRef,
                                        EdsCommand_PressShutterButton,
                                        EdsShutterButton_Completely_NonAF);
                                Log($"EdsSendCommand Completely_NonAF result=0x{err:X8}");
                                Thread.Sleep(350);
                                uint releaseErr = EdsSendCommand(cameraRef, EdsCommand_PressShutterButton,
                                    EdsShutterButton_Off);
                                Log($"EdsSendCommand Off after NonAF result=0x{releaseErr:X8}");

                            if (err == 0 && releaseErr != 0)
                            {
                                SetTitle($"Đã chụp nhưng lệnh nhả cò báo: 0x{releaseErr:X8}");
                            }
                            }
                        }
                    }

                    if (err == EdsError_TakePictureSpecialMovieModeNg)
                    {
                        Log("Capture failed: camera is in movie mode.");
                        SetTitle("Không thể chụp: camera đang ở chế độ Movie (0x00008D0C). " +
                            "Hãy chuyển núm chế độ sang P/Tv/Av/M.");
                    }
                    else if (err != 0)
                    {
                        Log($"Capture failed. err=0x{err:X8}");
                        Interlocked.Exchange(ref isUploadPending, 0);
                        Interlocked.Exchange(ref isCapturePending, 0);
                        SetCaptureButtonEnabled(true);
                        SetTitle($"Chụp thất bại: 0x{err:X8}");
                    }
                    else
                    {
                        Log("Capture command sent successfully. Waiting for Canon object event.");
                        SetTitle("Đã gửi lệnh chụp, đang chờ ảnh từ camera...");
                        SetUploadStatus("Đã gửi lệnh chụp, đang chờ Canon SDK trả ảnh...");
                        PumpCanonEventsUntilCaptureCompletes(requestedAt);
                    }

                    if (showResult)
                    {
                        Dispatcher.Invoke(() =>
                        {
                            MessageBox.Show(
                                err == 0
                                    ? "Đã gửi lệnh chụp. Chờ dòng trạng thái upload API trên màn hình."
                                    : $"Chụp thất bại: 0x{err:X8}",
                                "Photobooth");
                        });
                    }
                }
                catch (Exception ex)
                {
                    Log($"Capture exception: {ex}");
                    Interlocked.Exchange(ref isUploadPending, 0);
                    Interlocked.Exchange(ref isCapturePending, 0);
                    SetCaptureButtonEnabled(true);
                    _ = RestartLiveViewAsync("capture exception");
                    if (showResult) Dispatcher.Invoke(() =>
                        MessageBox.Show($"Capture Exception:\n{ex.Message}", "Photobooth"));
                    else
                        SetUploadStatus($"Capture Exception: {ex.Message}");
                }
            });
        }

        private uint PrepareCameraForHostCapture()
        {
            uint saveTo = EdsSaveTo_Host;
            uint err = EdsSetPropertyData(cameraRef, EdsPropertyID_SaveTo, 0,
                sizeof(uint), ref saveTo);
            Log($"EdsSetPropertyData SaveTo=Host result=0x{err:X8}");
            if (err != 0)
            {
                return err;
            }

            err = EdsSetCapacity(cameraRef, new EdsCapacity
            {
                NumberOfFreeClusters = int.MaxValue,
                BytesPerSector = 0x1000,
                Reset = 1
            });
            Log($"EdsSetCapacity result=0x{err:X8}");
            return err;
        }

        private void PumpCanonEventsUntilCaptureCompletes(long requestedAt)
        {
            Log("PumpCanonEventsUntilCaptureCompletes begin.");
            int pumpCount = 0;
            while (Volatile.Read(ref isCapturePending) == 1 &&
                   !shutdown.IsCancellationRequested &&
                   Environment.TickCount64 - requestedAt <= 30000)
            {
                uint eventErr;
                lock (cameraLock)
                {
                    eventErr = EdsGetEvent();
                }

                if (eventErr != 0)
                {
                    Log($"EdsGetEvent after capture error=0x{eventErr:X8}");
                    SetTitle($"EdsGetEvent sau chụp Error: 0x{eventErr:X8}");
                }
                else if (++pumpCount % 50 == 0)
                {
                    Log($"Still waiting for Canon object event. elapsedMs={Environment.TickCount64 - requestedAt}");
                }

                Thread.Sleep(20);
            }

            if (Volatile.Read(ref isCapturePending) == 1)
            {
                Log("Capture timeout: Canon SDK did not return image object event.");
                Interlocked.Exchange(ref isCapturePending, 0);
                SetCaptureButtonEnabled(true);
                SetTitle("Timeout: Canon SDK không trả ảnh sau khi chụp");
                SetUploadStatus("Canon SDK không trả ảnh nên chưa upload NAS. Thử chụp lại hoặc kiểm tra camera busy/card/live view.");
                _ = RestartLiveViewAsync("capture timeout in pump");
            }
        }

        private Task RestartLiveViewAsync(string reason)
        {
            return RunOnCameraThreadAsync(async () =>
            {
                try
                {
                    Log($"RestartLiveView requested. reason={reason}");

                    if (cameraRef == IntPtr.Zero || !isSessionOpen)
                    {
                        Log("RestartLiveView: camera session is not open, trying InitCameraAndLiveView.");
                        await ReconnectCameraAfterDisconnectAsync($"restart Live View without session: {reason}");
                        return;
                    }

                    uint outputErr;
                    lock (cameraLock)
                    {
                        uint evfMode = 1;
                        uint modeErr = EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_Mode, 0,
                            sizeof(uint), ref evfMode);
                        Log($"RestartLiveView EdsSetPropertyData Evf_Mode=1 result=0x{modeErr:X8}");

                        outputErr = EdsGetPropertyData(cameraRef, EdsPropertyID_Evf_OutputDevice, 0,
                            sizeof(uint), out uint evfOutputDevice);
                        Log($"RestartLiveView EdsGetPropertyData Evf_OutputDevice result=0x{outputErr:X8}, value=0x{evfOutputDevice:X8}");
                        if (outputErr == 0)
                        {
                            evfOutputDevice |= 2;
                            outputErr = EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_OutputDevice, 0,
                                sizeof(uint), ref evfOutputDevice);
                            Log($"RestartLiveView EdsSetPropertyData Evf_OutputDevice|PC result=0x{outputErr:X8}, value=0x{evfOutputDevice:X8}");
                        }
                    }

                    if (outputErr != 0)
                    {
                        Log($"RestartLiveView detected a stale session. error=0x{outputErr:X8}");
                        await ReconnectCameraAfterDisconnectAsync($"stale session while restarting Live View: {reason}");
                        return;
                    }

                    isLiveViewRunning = true;
                    Interlocked.Exchange(ref streamedFrameCount, 0);
                    StartStreaming();
                    ResetLiveViewIdleTimer(reason);
                    SetTitle("Canon Photobooth - restarting Live View...");
                    SetUploadStatus("Đã restart Live View.");
                }
                catch (Exception ex)
                {
                    Log($"RestartLiveView exception: {ex}");
                    SetTitle($"Restart Live View Error: {ex.Message}");
                }
            });
        }

        public Task WakeCameraAsync(string reason = "api")
        {
            return RunOnCameraThreadAsync(async () =>
            {
                if (cameraRef != IntPtr.Zero && isSessionOpen &&
                    Volatile.Read(ref isCameraResetting) == 0)
                {
                    Log($"WakeCamera: reusing the existing session. reason={reason}");
                    await RestartLiveViewAsync($"wake camera: {reason}");
                    return;
                }

                Log($"WakeCamera: no open session; reconnecting. reason={reason}");
                await ReconnectCameraAfterDisconnectAsync($"wake camera: {reason}");
            });
        }

        public bool IsCameraSessionOpen => Volatile.Read(ref isSessionOpen);

        public bool IsPhotoBoothReady =>
            IsCameraSessionOpen &&
            Volatile.Read(ref isCameraInitializing) == 0 &&
            Volatile.Read(ref isCameraResetting) == 0 &&
            Volatile.Read(ref isCapturePending) == 0 &&
            Volatile.Read(ref isUploadPending) == 0;

        private Task ReconnectCameraAfterDisconnectAsync(string reason)
        {
            return RunOnCameraThreadAsync(async () =>
            {
                bool resetStarted = false;
                try
                {
                    if (Interlocked.CompareExchange(ref isCameraResetting, 1, 0) != 0)
                    {
                        Log("ReconnectCameraAfterDisconnect skipped: reconnect already running.");
                        return;
                    }
                    resetStarted = true;

                    Log($"ReconnectCameraAfterDisconnect requested. reason={reason}");
                    SetCaptureButtonEnabled(false);
                    Interlocked.Exchange(ref isCapturePending, 0);
                    Interlocked.Exchange(ref streamedFrameCount, 0);

                    // Never release an EDSDK camera reference while the old EVF loop can
                    // still use it. Session churn and this race can leave some Canon bodies
                    // unavailable until their power is cycled.
                    isLiveViewRunning = false;
                    for (int i = 0; i < 40 && Volatile.Read(ref isStreamingLoopRunning) != 0; i++)
                    {
                        await Task.Delay(50, shutdown.Token);
                    }

                    if (Volatile.Read(ref isStreamingLoopRunning) != 0)
                    {
                        Log("Reconnect aborted: the previous Live View loop did not stop safely.");
                        SetUploadStatus("Live View cũ chưa dừng được; chưa đóng session để tránh làm treo camera.");
                        return;
                    }

                    lock (cameraLock)
                    {
                        ReleaseCameraSession();
                    }

                    for (int attempt = 1; attempt <= CameraReconnectRetryCount; attempt++)
                    {
                        Log($"ReconnectCameraAfterDisconnect attempt {attempt}/{CameraReconnectRetryCount}");
                        SetUploadStatus($"Đang đánh thức/kết nối lại camera ({attempt}/{CameraReconnectRetryCount})...");

                        await Task.Delay(CameraReconnectDelayMs, shutdown.Token);
                        await InitCameraAndLiveView();

                        if (cameraRef != IntPtr.Zero && isSessionOpen)
                        {
                            break;
                        }
                    }

                    if (cameraRef != IntPtr.Zero && isSessionOpen)
                    {
                        SetUploadStatus("Camera đã kết nối lại.");
                        SetCaptureButtonEnabled(true);
                    }
                    else
                    {
                        SetUploadStatus("Chưa kết nối lại được camera. Kiểm tra nguồn/USB rồi bấm Restart Live View.");
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Log($"ReconnectCameraAfterDisconnect exception: {ex}");
                    SetTitle($"Reconnect camera error: {ex.Message}");
                    SetUploadStatus("Kết nối lại camera thất bại. Kiểm tra camera rồi thử Restart Live View.");
                }
                finally
                {
                    if (resetStarted)
                    {
                        Interlocked.Exchange(ref isCameraResetting, 0);
                    }
                }
            });
        }

        private Task ResetCameraSessionAsync(string reason)
        {
            return RunOnCameraThreadAsync(async () =>
            {
                bool resetStarted = false;
                try
                {
                    if (Interlocked.CompareExchange(ref isCameraResetting, 1, 0) != 0)
                    {
                        Log("ResetCameraSession skipped: reset already running.");
                        return;
                    }
                    resetStarted = true;

                    Log($"ResetCameraSession requested. reason={reason}");
                    SetCaptureButtonEnabled(false);
                    SetUploadStatus("Upload xong. Đang reset camera session để chuẩn bị tấm tiếp theo...");

                    isLiveViewRunning = false;
                    for (int i = 0; i < 20 && Volatile.Read(ref isStreamingLoopRunning) != 0; i++)
                    {
                        await Task.Delay(50);
                    }

                    lock (cameraLock)
                    {
                        ReleaseCameraSession();
                    }

                    Interlocked.Exchange(ref streamedFrameCount, 0);
                    await Task.Delay(500, shutdown.Token);
                    await InitCameraAndLiveView();

                    // Canon có thể đã trả frame EVF nhưng bộ phận chụp vẫn còn busy sau khi
                    // mở lại session. Giữ khóa reset thêm một nhịp để lần chụp kế tiếp không
                    // bị SDK nhận lệnh nhưng camera không tạo file/object event.
                    const int cameraSettleDelayMs = 3500;
                    Log($"ResetCameraSession waiting for camera settle. delayMs={cameraSettleDelayMs}");
                    SetUploadStatus("Camera đã kết nối lại, đang chờ sẵn sàng chụp tấm tiếp theo...");
                    await Task.Delay(cameraSettleDelayMs, shutdown.Token);
                    Log("ResetCameraSession completed. Camera is ready for next capture.");
                    SetUploadStatus("Camera đã sẵn sàng chụp tấm tiếp theo.");
                    SetCaptureButtonEnabled(true);
                }
                catch (Exception ex)
                {
                    Log($"ResetCameraSession exception: {ex}");
                    SetCaptureButtonEnabled(true);
                    SetTitle($"Reset camera session error: {ex.Message}");
                }
                finally
                {
                    if (resetStarted)
                    {
                        Interlocked.Exchange(ref isCameraResetting, 0);
                    }
                }
            });
        }

    }
}
