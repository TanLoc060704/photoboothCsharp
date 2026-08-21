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
        private static readonly byte[] CapturedImageHeader = Encoding.ASCII.GetBytes("CAPTURE:");
        private const string PhotoUrlMessagePrefix = "PHOTO_URL:";
        private static readonly Uri ApiBaseUri = new("http://42.113.200.3:8080/");
        private const string ApiUsername = "admin_tong";
        private const string ApiPassword = "1234";

        // ============================================================
        // VARIABLES
        // ============================================================

        private IntPtr cameraRef = IntPtr.Zero;
        private bool isSdkInitialized = false;
        private bool isSessionOpen = false;
        private bool isLiveViewRunning = false;
        private readonly object cameraLock = new();
        private readonly ConcurrentDictionary<Guid, WebSocketClient> clients = new();
        private readonly CancellationTokenSource shutdown = new();
        private HttpListener? webSocketServer;
        private long streamedFrameCount;
        private int isCapturePending;
        private long captureRequestedAt;
        private readonly EdsObjectEventHandler objectEventHandler;
        private readonly HttpClient apiClient = new() { BaseAddress = ApiBaseUri };
        private readonly SemaphoreSlim loginLock = new(1, 1);
        private string? apiToken;

        public MainWindow()
        {
            objectEventHandler = HandleObjectEvent;
            InitializeComponent();
            StartWebSocketServer();
            Task.Run(() => InitCameraAndLiveView());
        }

        // ============================================================
        // WEBSOCKET SERVER
        // ============================================================

        private void StartWebSocketServer()
        {
            webSocketServer = new HttpListener();
            webSocketServer.Prefixes.Add("http://localhost:8080/");

            try
            {
                webSocketServer.Start();
                _ = Task.Run(() => AcceptWebSocketClientsAsync(shutdown.Token));
                SetTitle("Canon Photobooth - WebSocket ws://localhost:8080");
            }
            catch (Exception ex)
            {
                SetTitle($"WebSocket server error: {ex.Message}");
            }
        }

        private async Task AcceptWebSocketClientsAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested && webSocketServer?.IsListening == true)
            {
                try
                {
                    HttpListenerContext context = await webSocketServer.GetContextAsync();
                    if (!context.Request.IsWebSocketRequest)
                    {
                        context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                        context.Response.Close();
                        continue;
                    }

                    HttpListenerWebSocketContext webSocketContext =
                        await context.AcceptWebSocketAsync(subProtocol: null);
                    var client = new WebSocketClient(webSocketContext.WebSocket, cancellationToken);
                    clients[client.Id] = client;
                    _ = HandleClientAsync(client, cancellationToken);
                }
                catch (Exception) when (cancellationToken.IsCancellationRequested || webSocketServer?.IsListening != true)
                {
                    break;
                }
                catch (Exception ex)
                {
                    SetTitle($"WebSocket accept error: {ex.Message}");
                }
            }
        }

        private async Task HandleClientAsync(WebSocketClient client, CancellationToken cancellationToken)
        {
            Task sender = client.SendFramesAsync();
            byte[] receiveBuffer = new byte[1024];

            try
            {
                while (client.Socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
                {
                    WebSocketReceiveResult result = await client.Socket.ReceiveAsync(receiveBuffer, cancellationToken);
                    if (result.MessageType == WebSocketMessageType.Close)
                        break;

                    using var message = new MemoryStream();
                    message.Write(receiveBuffer, 0, result.Count);
                    while (!result.EndOfMessage)
                    {
                        result = await client.Socket.ReceiveAsync(receiveBuffer, cancellationToken);
                        message.Write(receiveBuffer, 0, result.Count);
                    }

                    if (result.MessageType == WebSocketMessageType.Text &&
                        System.Text.Encoding.UTF8.GetString(message.ToArray()).Trim()
                            .Equals("CAPTURE", StringComparison.OrdinalIgnoreCase))
                    {
                        _ = CapturePhotoAsync();
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (WebSocketException) { }
            finally
            {
                clients.TryRemove(client.Id, out _);
                client.Complete();
                try { await sender; } catch { }
                client.Dispose();
            }
        }

        private void BroadcastFrame(byte[] jpegBuffer)
        {
            foreach (WebSocketClient client in clients.Values)
                client.TryQueueFrame(jpegBuffer);
        }

        private void BroadcastCapturedImage(byte[] jpegBuffer)
        {
            byte[] message = new byte[CapturedImageHeader.Length + jpegBuffer.Length];
            Buffer.BlockCopy(CapturedImageHeader, 0, message, 0, CapturedImageHeader.Length);
            Buffer.BlockCopy(jpegBuffer, 0, message, CapturedImageHeader.Length, jpegBuffer.Length);

            foreach (WebSocketClient client in clients.Values)
                client.QueueCapturedImage(message);
        }

        private void BroadcastPhotoUrl(PhotoUploadResponse photo)
        {
            string json = JsonSerializer.Serialize(photo);
            byte[] message = Encoding.UTF8.GetBytes(PhotoUrlMessagePrefix + json);

            foreach (WebSocketClient client in clients.Values)
                client.QueueTextMessage(message);
        }

        private uint HandleObjectEvent(uint inEvent, IntPtr inRef, IntPtr inContext)
        {
            if (inRef == IntPtr.Zero) return 0;

            try
            {
                if (inEvent == EdsObjectEvent_DirItemRequestTransfer)
                    DownloadCapturedImage(inRef);
            }
            catch (Exception ex)
            {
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

            lock (cameraLock)
            {
                uint err = EdsGetDirectoryItemInfo(directoryItemRef, out EdsDirectoryItemInfo info);
                if (err != 0)
                {
                    SetTitle($"EdsGetDirectoryItemInfo Error: 0x{err:X8}");
                    return;
                }

                string extension = Path.GetExtension(info.FileName);
                if (!extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
                    !extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                {
                    EdsDownloadCancel(directoryItemRef);
                    SetTitle($"Bỏ qua file không phải JPEG: {info.FileName}");
                    return;
                }

                err = EdsCreateMemoryStream(info.Size, out streamRef);
                if (err != 0)
                {
                    SetTitle($"Create capture stream Error: 0x{err:X8}");
                    return;
                }

                try
                {
                    err = EdsDownload(directoryItemRef, info.Size, streamRef);
                    if (err != 0)
                    {
                        SetTitle($"EdsDownload photo Error: 0x{err:X8}");
                        return;
                    }

                    err = EdsDownloadComplete(directoryItemRef);
                    if (err != 0)
                    {
                        SetTitle($"EdsDownloadComplete Error: 0x{err:X8}");
                        return;
                    }

                    err = EdsGetPointer(streamRef, out IntPtr dataPtr);
                    if (err != 0 || dataPtr == IntPtr.Zero || info.Size > int.MaxValue)
                    {
                        SetTitle($"Get captured image buffer Error: 0x{err:X8}");
                        return;
                    }

                    byte[] photo = new byte[(int)info.Size];
                    Marshal.Copy(dataPtr, photo, 0, photo.Length);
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
                    Interlocked.Exchange(ref isCapturePending, 0);
                }
            }
        }

        private async Task UploadAndBroadcastPhotoAsync(
            byte[] photo,
            string fileName,
            long requestedAt,
            long downloadStartedAt)
        {
            try
            {
                PhotoUploadResponse uploadedPhoto = await UploadPhotoAsync(photo, fileName, shutdown.Token);
                BroadcastPhotoUrl(uploadedPhoto);
                SetUploadStatus($"Upload OK: {uploadedPhoto.Url}");

                long completedAt = Environment.TickCount64;
                long cameraWaitMs = requestedAt > 0
                    ? Math.Max(0, downloadStartedAt - requestedAt)
                    : 0;
                long totalMs = requestedAt > 0
                    ? completedAt - requestedAt
                    : completedAt - downloadStartedAt;
                SetTitle($"Đã upload {uploadedPhoto.FileName} | Camera: {cameraWaitMs} ms | Tổng: {totalMs} ms");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                SetUploadStatus($"Upload lỗi: {ex.Message}");
                SetTitle($"Upload photo API error: {ex.Message}");
            }
        }

        private async Task<PhotoUploadResponse> UploadPhotoAsync(
            byte[] photo,
            string fileName,
            CancellationToken cancellationToken)
        {
            string token = await EnsureApiTokenAsync(cancellationToken);
            using HttpResponseMessage response = await SendPhotoUploadRequestAsync(
                photo,
                fileName,
                token,
                cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await ClearApiTokenAsync();
                token = await EnsureApiTokenAsync(cancellationToken);
                using HttpResponseMessage retryResponse = await SendPhotoUploadRequestAsync(
                    photo,
                    fileName,
                    token,
                    cancellationToken);
                retryResponse.EnsureSuccessStatusCode();

                PhotoUploadResponse? retryUploadedPhoto =
                    await retryResponse.Content.ReadFromJsonAsync<PhotoUploadResponse>(cancellationToken);
                return retryUploadedPhoto ?? throw new InvalidOperationException("Photo API returned empty response.");
            }

            response.EnsureSuccessStatusCode();
            PhotoUploadResponse? uploadedPhoto =
                await response.Content.ReadFromJsonAsync<PhotoUploadResponse>(cancellationToken);

            return uploadedPhoto ?? throw new InvalidOperationException("Photo API returned empty response.");
        }

        private async Task<HttpResponseMessage> SendPhotoUploadRequestAsync(
            byte[] photo,
            string fileName,
            string token,
            CancellationToken cancellationToken)
        {
            using var form = new MultipartFormDataContent();
            using var imageContent = new ByteArrayContent(photo);
            imageContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(imageContent, "file", fileName);

            using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/photos");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Content = form;

            return await apiClient.SendAsync(request, cancellationToken);
        }

        private async Task<string> EnsureApiTokenAsync(CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(apiToken))
                return apiToken;

            await loginLock.WaitAsync(cancellationToken);
            try
            {
                if (!string.IsNullOrWhiteSpace(apiToken))
                    return apiToken;

                using HttpResponseMessage response = await apiClient.PostAsJsonAsync(
                    "api/v1/auth/login",
                    new LoginRequest(ApiUsername, ApiPassword),
                    cancellationToken);
                response.EnsureSuccessStatusCode();

                LoginResponse? login =
                    await response.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken);
                apiToken = login?.Token;

                return !string.IsNullOrWhiteSpace(apiToken)
                    ? apiToken
                    : throw new InvalidOperationException("Login API did not return token.");
            }
            finally
            {
                loginLock.Release();
            }
        }

        private async Task ClearApiTokenAsync()
        {
            await loginLock.WaitAsync();
            try
            {
                apiToken = null;
            }
            finally
            {
                loginLock.Release();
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

                err = EdsSetObjectEventHandler(cameraRef, EdsObjectEvent_All,
                    objectEventHandler, IntPtr.Zero);
                if (err != 0)
                {
                    SetTitle($"EdsSetObjectEventHandler Error: 0x{err:X8}");
                    return;
                }

                // Host buộc camera phát DirItemRequestTransfer để backend tải ảnh ngay.
                uint saveTo = EdsSaveTo_Host;
                err = EdsSetPropertyData(cameraRef, EdsPropertyID_SaveTo, 0,
                    sizeof(uint), ref saveTo);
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

                await Task.Delay(300);

                // Evf_OutputDevice = PC mới là thao tác thực sự khởi động EVF stream.
                // Giữ nguyên output hiện có (ví dụ màn hình camera) và bổ sung output PC.
                err = EdsGetPropertyData(cameraRef, EdsPropertyID_Evf_OutputDevice, 0,
                    sizeof(uint), out uint evfOutputDevice);
                if (err != 0)
                {
                    SetTitle($"Get Evf_OutputDevice Error: 0x{err:X8}");
                    return;
                }

                evfOutputDevice |= 2; // kEdsEvfOutputDevice_PC
                err = EdsSetPropertyData(cameraRef, EdsPropertyID_Evf_OutputDevice, 0,
                    sizeof(uint), ref evfOutputDevice);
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
                int consecutiveErrors = 0;
                long lastLocalPreviewAt = 0;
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

                            long requestedAt = Interlocked.Read(ref captureRequestedAt);
                            if (Volatile.Read(ref isCapturePending) == 1 &&
                                requestedAt > 0 && Environment.TickCount64 - requestedAt > 30000)
                            {
                                Interlocked.Exchange(ref isCapturePending, 0);
                                SetTitle("Quá 30 giây chưa nhận được ảnh chụp; đã tiếp tục Live View");
                            }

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
                                                if (now - lastLocalPreviewAt >= 200)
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

                    // Khi chụp, poll object event nhanh để bắt đầu tải file ngay khi Canon báo sẵn sàng.
                    await Task.Delay(Volatile.Read(ref isCapturePending) == 1 ? 10 : 50);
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

            SetUploadStatus("Đang chụp ảnh và chờ upload API...");
            _ = CapturePhotoAsync(showResult: true);
        }

        private Task CapturePhotoAsync(bool showResult = false)
        {
            return Task.Run(() =>
            {
                try
                {
                    Interlocked.Exchange(ref captureRequestedAt, Environment.TickCount64);
                    Interlocked.Exchange(ref isCapturePending, 1);
                    uint err = 1;
                    lock (cameraLock)
                    {
                        if (cameraRef != IntPtr.Zero && isSessionOpen)
                        {
                            // EOS M50 ổn định hơn khi mô phỏng đúng chuỗi nút chụp vật lý.
                            uint halfwayErr = EdsSendCommand(cameraRef,
                                EdsCommand_PressShutterButton, EdsShutterButton_Halfway);
                            if (halfwayErr == 0)
                            {
                                Thread.Sleep(250);
                                err = EdsSendCommand(cameraRef,
                                    EdsCommand_PressShutterButton, EdsShutterButton_Completely);
                            }
                            else
                            {
                                err = halfwayErr;
                            }

                            // Luôn nhả cò để camera không bị kẹt trạng thái busy.
                            Thread.Sleep(100);
                            uint releaseErr = EdsSendCommand(cameraRef,
                                EdsCommand_PressShutterButton, EdsShutterButton_Off);

                            // Nếu AF không khóa được, thử một lần Non-AF cho kiosk pre-focus/MF.
                            if (err == EdsError_TakePictureAfNg)
                            {
                                err = EdsSendCommand(cameraRef,
                                    EdsCommand_PressShutterButton,
                                    EdsShutterButton_Completely_NonAF);
                                Thread.Sleep(100);
                                EdsSendCommand(cameraRef, EdsCommand_PressShutterButton,
                                    EdsShutterButton_Off);
                            }

                            if (err == 0 && releaseErr != 0)
                            {
                                SetTitle($"Đã chụp nhưng lệnh nhả cò báo: 0x{releaseErr:X8}");
                            }
                        }
                    }

                    if (err == EdsError_TakePictureSpecialMovieModeNg)
                    {
                        SetTitle("Không thể chụp: camera đang ở chế độ Movie (0x00008D0C). " +
                            "Hãy chuyển núm chế độ sang P/Tv/Av/M.");
                    }
                    else if (err != 0)
                    {
                        Interlocked.Exchange(ref isCapturePending, 0);
                        SetTitle($"Chụp thất bại: 0x{err:X8}");
                    }
                    else
                    {
                        SetTitle("Đã gửi lệnh chụp, đang chờ ảnh từ camera...");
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
                    Interlocked.Exchange(ref isCapturePending, 0);
                    if (showResult) Dispatcher.Invoke(() =>
                        MessageBox.Show($"Capture Exception:\n{ex.Message}", "Photobooth"));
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

        private void SetUploadStatus(string text)
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    txtUploadStatus.Text = text;
                }));
            }
            catch { }
        }

        private static void ScheduleBuildOutputCleanup()
        {
            string? projectRoot = FindProjectRoot();
            if (projectRoot is null)
                return;

            string[] targets =
            [
                Path.Combine(projectRoot, "bin"),
                Path.Combine(projectRoot, "obj"),
                Path.Combine(projectRoot, "artifacts"),
                Path.Combine(projectRoot, ".build-check")
            ];

            string targetList = string.Join(
                ",",
                targets.Select(path => "'" + path.Replace("'", "''") + "'"));

            string script =
                "$ErrorActionPreference = 'SilentlyContinue';" +
                $"Wait-Process -Id {Environment.ProcessId};" +
                "Start-Sleep -Milliseconds 500;" +
                $"foreach ($path in @({targetList})) " +
                "{ if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force } }";

            string encodedScript = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -EncodedCommand {encodedScript}",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            };

            try { Process.Start(startInfo); } catch { }
        }

        private static string? FindProjectRoot()
        {
            foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
            {
                var directory = new DirectoryInfo(start);
                while (directory is not null)
                {
                    if (File.Exists(Path.Combine(directory.FullName, "photoboothC.csproj")))
                        return directory.FullName;

                    directory = directory.Parent;
                }
            }

            return null;
        }

        // ============================================================
        // WINDOW CLOSED
        // ============================================================

        protected override void OnClosed(EventArgs e)
        {
            isLiveViewRunning = false;
            shutdown.Cancel();
            try { webSocketServer?.Stop(); } catch { }
            foreach (WebSocketClient client in clients.Values)
                client.Dispose();
            clients.Clear();
            apiClient.Dispose();
            loginLock.Dispose();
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

            ScheduleBuildOutputCleanup();
            base.OnClosed(e);
        }

        private sealed class WebSocketClient : IDisposable
        {
            private readonly CancellationToken cancellationToken;
            private readonly Channel<byte[]> frames = Channel.CreateBounded<byte[]>(
                new BoundedChannelOptions(1)
                {
                    FullMode = BoundedChannelFullMode.DropOldest,
                    SingleReader = true,
                    SingleWriter = false
                });
            private readonly Channel<byte[]> capturedImages = Channel.CreateUnbounded<byte[]>(
                new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
            private readonly Channel<byte[]> textMessages = Channel.CreateUnbounded<byte[]>(
                new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
            private readonly Channel<bool> sendSignal = Channel.CreateBounded<bool>(1);

            public Guid Id { get; } = Guid.NewGuid();
            public WebSocket Socket { get; }

            public WebSocketClient(WebSocket socket, CancellationToken cancellationToken)
            {
                Socket = socket;
                this.cancellationToken = cancellationToken;
            }

            public void TryQueueFrame(byte[] frame)
            {
                frames.Writer.TryWrite(frame);
                sendSignal.Writer.TryWrite(true);
            }

            public void QueueCapturedImage(byte[] image)
            {
                capturedImages.Writer.TryWrite(image);
                sendSignal.Writer.TryWrite(true);
            }

            public void QueueTextMessage(byte[] message)
            {
                textMessages.Writer.TryWrite(message);
                sendSignal.Writer.TryWrite(true);
            }

            public void Complete()
            {
                frames.Writer.TryComplete();
                capturedImages.Writer.TryComplete();
                textMessages.Writer.TryComplete();
                sendSignal.Writer.TryComplete();
            }

            public async Task SendFramesAsync()
            {
                await foreach (bool _ in sendSignal.Reader.ReadAllAsync(cancellationToken))
                {
                    if (Socket.State != WebSocketState.Open) break;

                    // Ảnh chụp không được drop; luôn ưu tiên gửi trước frame preview.
                    while (capturedImages.Reader.TryRead(out byte[]? photo))
                        await Socket.SendAsync(photo, WebSocketMessageType.Binary, true, cancellationToken);

                    while (textMessages.Reader.TryRead(out byte[]? textMessage))
                        await Socket.SendAsync(textMessage, WebSocketMessageType.Text, true, cancellationToken);

                    if (frames.Reader.TryRead(out byte[]? frame))
                        await Socket.SendAsync(frame, WebSocketMessageType.Binary, true, cancellationToken);
                }
            }

            public void Dispose()
            {
                Complete();
                Socket.Dispose();
            }
        }

        private sealed record LoginRequest(
            [property: JsonPropertyName("username")] string Username,
            [property: JsonPropertyName("password")] string Password);

        private sealed record LoginResponse(
            [property: JsonPropertyName("token")] string Token);

        private sealed record PhotoUploadResponse(
            [property: JsonPropertyName("fileName")] string FileName,
            [property: JsonPropertyName("url")] string Url);
    }
}
