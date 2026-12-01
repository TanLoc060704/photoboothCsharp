using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace photoboothC;

public static class PhotoBoothSettingsStore
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true
    };

    public static string SettingsFilePath => Path.Combine(AppContext.BaseDirectory, "photobooth.json");

    internal static int LoadPrintRotation(string printerName) =>
        LoadRoot()["PrintRotationByPrinter"]?[printerName]?.GetValue<int>() ?? 0;

    internal static void SavePrintRotation(string printerName, int degrees)
    {
        JsonNode root = LoadRoot();
        JsonObject rotations = root["PrintRotationByPrinter"] as JsonObject ?? new JsonObject();
        root["PrintRotationByPrinter"] = rotations;
        rotations[printerName] = degrees;
        File.WriteAllText(SettingsFilePath, root.ToJsonString(WriteOptions));
    }

    public static PhotoBoothOptions Load()
    {
        JsonNode root = LoadRoot();
        JsonNode? section = root[PhotoBoothOptions.SectionName];

        return new PhotoBoothOptions
        {
            BackendBaseUrl = section?["BackendBaseUrl"]?.GetValue<string>() ?? string.Empty,
            DeviceCode = section?["DeviceCode"]?.GetValue<string>() ?? string.Empty,
            ApiKey = section?["ApiKey"]?.GetValue<string>() ?? string.Empty,
            StatusUpdateIntervalSeconds = section?["StatusUpdateIntervalSeconds"]?.GetValue<int>() ?? 10,
            AutoCloseAfterMinutes = section?["AutoCloseAfterMinutes"]?.GetValue<int>() ?? 0,
            LiveViewIdleTimeoutMinutes = section?["LiveViewIdleTimeoutMinutes"]?.GetValue<int>() ?? 4
        };
    }

    public static void Save(PhotoBoothOptions options)
    {
        JsonNode root = LoadRoot();
        JsonObject section = root[PhotoBoothOptions.SectionName] as JsonObject ?? new JsonObject();
        root[PhotoBoothOptions.SectionName] = section;

        section["BackendBaseUrl"] = options.BackendBaseUrl.Trim();
        section["DeviceCode"] = options.DeviceCode.Trim();
        section["ApiKey"] = options.ApiKey.Trim();
        section["StatusUpdateIntervalSeconds"] = options.StatusUpdateIntervalSeconds;
        section["AutoCloseAfterMinutes"] = options.AutoCloseAfterMinutes;
        section["LiveViewIdleTimeoutMinutes"] = options.LiveViewIdleTimeoutMinutes;

        File.WriteAllText(SettingsFilePath, root.ToJsonString(WriteOptions));
    }

    private static JsonNode LoadRoot()
    {
        if (!File.Exists(SettingsFilePath))
        {
            return new JsonObject
            {
                [PhotoBoothOptions.SectionName] = new JsonObject()
            };
        }

        string json = File.ReadAllText(SettingsFilePath);
        return JsonNode.Parse(json) ?? new JsonObject
        {
            [PhotoBoothOptions.SectionName] = new JsonObject()
        };
    }
}
