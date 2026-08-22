using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.IO;

namespace photoboothC;

[ApiController]
public sealed class PhotosController : ControllerBase
{
    private readonly PhotoStorageService _photoStorageService;

    public PhotosController(PhotoStorageService photoStorageService)
    {
        _photoStorageService = photoStorageService;
    }

    [HttpPost("/api/v1/photos")]
    public async Task<ActionResult<UploadPhotoResponse>> Upload([FromForm] IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return BadRequest(new { message = "Multipart field 'file' is required." });
        }

        try
        {
            var fileName = await _photoStorageService.StoreAsync(file, cancellationToken);
            return Ok(new UploadPhotoResponse(fileName, _photoStorageService.BuildPublicUrl(fileName)));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (PhotoStorageException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { message = ex.Message, webDavStatusCode = ex.StatusCode });
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = ex.Message });
        }
    }

    [HttpGet("/media/{fileName}")]
    public async Task<IActionResult> View(string fileName, CancellationToken cancellationToken)
    {
        try
        {
            var photo = await _photoStorageService.LoadAsync(fileName, cancellationToken);
            Response.Headers.CacheControl = "public,max-age=2592000";
            return File(photo.Content, photo.ContentType);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (FileNotFoundException)
        {
            return NotFound(new { message = "Photo not found." });
        }
        catch (PhotoStorageException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { message = ex.Message, webDavStatusCode = ex.StatusCode });
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = ex.Message });
        }
    }
}
