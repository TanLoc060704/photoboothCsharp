using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace photoboothC;

[ApiController]
public sealed class CameraController : ControllerBase
{
    [HttpPost("/api/v1/camera/wake")]
    public async Task<IActionResult> Wake(CancellationToken cancellationToken)
    {
        MainWindow? window = MainWindow.Current;
        if (window is null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Camera window is not ready."
            });
        }

        await window.WakeCameraAsync("HTTP POST /api/v1/camera/wake");
        cancellationToken.ThrowIfCancellationRequested();

        return Ok(new
        {
            connected = window.IsCameraSessionOpen,
            message = window.IsCameraSessionOpen
                ? "Camera connected."
                : "Camera still not visible. Check camera power, USB, or Auto Power Off."
        });
    }

    [HttpGet("/api/v1/camera/status")]
    public IActionResult Status()
    {
        MainWindow? window = MainWindow.Current;
        return Ok(new
        {
            ready = window?.IsPhotoBoothReady ?? false,
            connected = window?.IsCameraSessionOpen ?? false
        });
    }
}
