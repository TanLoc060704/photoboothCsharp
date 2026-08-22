using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using System.IO;
using System.Net.Http;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace photoboothC;

public sealed class PhotoStorageService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    };

    private readonly HttpClient _httpClient;
    private readonly StorageOptions _options;

    public PhotoStorageService(HttpClient httpClient, IOptions<StorageOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<string> StoreAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length == 0)
        {
            throw new ArgumentException("File is empty.", nameof(file));
        }

        var extension = GetExtension(file.FileName);
        if (!AllowedExtensions.Contains(extension))
        {
            throw new ArgumentException("Only jpg, jpeg, png, and webp images are allowed.", nameof(file));
        }

        var fileName = $"{Guid.NewGuid():D}{extension}";
        var webDavUrl = BuildWebDavUrl(fileName);

        await using var stream = file.OpenReadStream();
        using var content = new StreamContent(stream);
        content.Headers.ContentType = new MediaTypeHeaderValue(ResolveContentType(fileName));

        using var request = new HttpRequestMessage(HttpMethod.Put, webDavUrl);
        request.Headers.Authorization = AuthenticationHeaderValue.Parse(BuildBasicAuthHeader());
        request.Content = content;

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Created or HttpStatusCode.NoContent)
        {
            return fileName;
        }

        throw new PhotoStorageException($"WebDAV upload failed with status {(int)response.StatusCode}.", (int)response.StatusCode);
    }

    public async Task<StoredPhoto> LoadAsync(string fileName, CancellationToken cancellationToken)
    {
        ValidateFileName(fileName);

        using var request = new HttpRequestMessage(HttpMethod.Get, BuildWebDavUrl(fileName));
        request.Headers.Authorization = AuthenticationHeaderValue.Parse(BuildBasicAuthHeader());

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new FileNotFoundException("Photo does not exist.", fileName);
        }

        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new PhotoStorageException($"WebDAV download failed with status {(int)response.StatusCode}.", (int)response.StatusCode);
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return new StoredPhoto(bytes, ResolveContentType(fileName));
    }

    public string BuildPublicUrl(string fileName)
    {
        ValidateFileName(fileName);
        return $"{_options.PublicUrl.TrimEnd('/')}/{Uri.EscapeDataString(fileName)}";
    }

    private string BuildWebDavUrl(string fileName)
    {
        ValidateStorageOptions();
        ValidateFileName(fileName);
        return $"{_options.WebDavBaseUrl.TrimEnd('/')}/{Uri.EscapeDataString(fileName)}";
    }

    private string BuildBasicAuthHeader()
    {
        ValidateStorageOptions();
        var raw = $"{_options.WebDavUsername}:{_options.WebDavPassword}";
        return $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes(raw))}";
    }

    private string ResolveContentType(string fileName)
    {
        return GetExtension(fileName).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
    }

    private string GetExtension(string fileName)
    {
        return Path.GetExtension(fileName);
    }

    private static void ValidateFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("File name is required.", nameof(fileName));
        }

        if (fileName.Contains('/') || fileName.Contains('\\') || fileName.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("Invalid file name.", nameof(fileName));
        }
    }

    private void ValidateStorageOptions()
    {
        if (string.IsNullOrWhiteSpace(_options.PublicUrl) ||
            string.IsNullOrWhiteSpace(_options.WebDavBaseUrl) ||
            string.IsNullOrWhiteSpace(_options.WebDavUsername) ||
            string.IsNullOrWhiteSpace(_options.WebDavPassword))
        {
            throw new InvalidOperationException("Storage configuration is incomplete.");
        }
    }
}
