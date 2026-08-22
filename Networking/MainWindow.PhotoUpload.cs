using System;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace photoboothC
{
    public partial class MainWindow
    {
        private async Task UploadAndBroadcastPhotoAsync(
            byte[] photo,
            string fileName,
            long requestedAt,
            long downloadStartedAt)
        {
            var uploadWatch = Stopwatch.StartNew();
            try
            {
                Log($"Upload start. file={fileName}, bytes={photo.Length}");
                SetUploadStatus($"Đã nhận ảnh từ camera, bắt đầu upload API ({photo.Length / 1024:N0} KB)...");
                PhotoUploadResponse uploadedPhoto = await UploadPhotoAsync(photo, fileName, shutdown.Token);
                Log($"Upload success. fileName={uploadedPhoto.FileName}, url={uploadedPhoto.Url}, elapsedMs={uploadWatch.ElapsedMilliseconds}");
                BroadcastPhotoUrl(uploadedPhoto);
                SetUploadStatus($"Upload OK ({uploadWatch.ElapsedMilliseconds} ms): {uploadedPhoto.Url}");

                long completedAt = Environment.TickCount64;
                long cameraWaitMs = requestedAt > 0
                    ? Math.Max(0, downloadStartedAt - requestedAt)
                    : 0;
                long totalMs = requestedAt > 0
                    ? completedAt - requestedAt
                    : completedAt - downloadStartedAt;
                SetTitle($"Đã upload {uploadedPhoto.FileName} | Camera: {cameraWaitMs} ms | Tổng: {totalMs} ms");
                SetUploadStatus("Upload xong. Camera đã sẵn sàng chụp tấm tiếp theo.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log($"Upload error: {ex}");
                SetUploadStatus($"Upload lỗi: {ex.Message}");
                SetTitle($"Upload photo API error: {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref isUploadPending, 0);
                SetCaptureButtonEnabled(Volatile.Read(ref isCameraResetting) == 0);
            }
        }

        private async Task<PhotoUploadResponse> UploadPhotoAsync(
            byte[] photo,
            string fileName,
            CancellationToken cancellationToken)
        {
            var apiWatch = Stopwatch.StartNew();
            using HttpResponseMessage response = await SendPhotoUploadRequestAsync(
                photo,
                fileName,
                cancellationToken);
            Log($"Photo API response. status={(int)response.StatusCode}, reason={response.ReasonPhrase}, elapsedMs={apiWatch.ElapsedMilliseconds}");
            SetUploadStatus($"API upload response: {(int)response.StatusCode} sau {apiWatch.ElapsedMilliseconds} ms");

            if (!response.IsSuccessStatusCode)
            {
                string error = await response.Content.ReadAsStringAsync(cancellationToken);
                Log($"Photo API error body: {error}");
                throw new HttpRequestException(
                    $"Photo API failed with {(int)response.StatusCode} {response.ReasonPhrase}: {error}");
            }

            PhotoUploadResponse? uploadedPhoto =
                await response.Content.ReadFromJsonAsync<PhotoUploadResponse>(cancellationToken);

            return uploadedPhoto ?? throw new InvalidOperationException("Photo API returned empty response.");
        }

        private async Task<HttpResponseMessage> SendPhotoUploadRequestAsync(
            byte[] photo,
            string fileName,
            CancellationToken cancellationToken)
        {
            using var form = new MultipartFormDataContent();
            using var imageContent = new ByteArrayContent(photo);
            imageContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(imageContent, "file", fileName);

            using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/photos");
            request.Content = form;

            return await apiClient.SendAsync(request, cancellationToken);
        }

        private sealed record PhotoUploadResponse(
            [property: JsonPropertyName("fileName")] string FileName,
            [property: JsonPropertyName("url")] string Url);
    }
}
