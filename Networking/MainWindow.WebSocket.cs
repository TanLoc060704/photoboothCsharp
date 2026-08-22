using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace photoboothC
{
    public partial class MainWindow
    {
        // ============================================================
        // WEBSOCKET SERVER
        // ============================================================

        private void StartWebSocketServer()
        {
            webSocketServer = new HttpListener();
            webSocketServer.Prefixes.Add("http://localhost:8080/");
            Log("Starting WebSocket server on http://localhost:8080/");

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

    }
}
