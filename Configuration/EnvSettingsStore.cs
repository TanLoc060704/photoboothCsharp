using System.IO;
using System.Text;

namespace photoboothC;

public static class EnvSettingsStore
{
    private const string StoragePublicUrlKey = "Storage__PublicUrl";
    private const string StorageWebDavBaseUrlKey = "Storage__WebDavBaseUrl";
    private const string StorageWebDavUsernameKey = "Storage__WebDavUsername";
    private const string StorageWebDavPasswordKey = "Storage__WebDavPassword";
    private const string KestrelHttpUrlKey = "Kestrel__Endpoints__Http__Url";
    private const string PrintJobsApiKey = "PrintJobs__ApiKey";
    private const string PrintJobsPrinterNameKey = "PrintJobs__PrinterName";

    public static string EnvFilePath => Path.Combine(AppContext.BaseDirectory, ".env");

    public static EnvSettings Load()
    {
        Dictionary<string, string> values = LoadValues();

        return new EnvSettings
        {
            StoragePublicUrl = values.GetValueOrDefault(StoragePublicUrlKey, string.Empty),
            StorageWebDavBaseUrl = values.GetValueOrDefault(StorageWebDavBaseUrlKey, string.Empty),
            StorageWebDavUsername = values.GetValueOrDefault(StorageWebDavUsernameKey, string.Empty),
            StorageWebDavPassword = values.GetValueOrDefault(StorageWebDavPasswordKey, string.Empty),
            KestrelHttpUrl = values.GetValueOrDefault(KestrelHttpUrlKey, string.Empty),
            PrintJobsApiKey = values.GetValueOrDefault(PrintJobsApiKey, string.Empty),
            PrintJobsPrinterName = values.GetValueOrDefault(PrintJobsPrinterNameKey, new PrintJobOptions().PrinterName)
        };
    }

    public static void Save(EnvSettings settings)
    {
        Dictionary<string, string> values = LoadValues();

        values[StoragePublicUrlKey] = settings.StoragePublicUrl.Trim();
        values[StorageWebDavBaseUrlKey] = settings.StorageWebDavBaseUrl.Trim();
        values[StorageWebDavUsernameKey] = settings.StorageWebDavUsername.Trim();
        values[StorageWebDavPasswordKey] = settings.StorageWebDavPassword.Trim();
        values[KestrelHttpUrlKey] = settings.KestrelHttpUrl.Trim();
        values[PrintJobsApiKey] = settings.PrintJobsApiKey.Trim();
        values[PrintJobsPrinterNameKey] = settings.PrintJobsPrinterName.Trim();

        var builder = new StringBuilder();
        foreach (KeyValuePair<string, string> item in values)
        {
            builder.Append(item.Key);
            builder.Append('=');
            builder.AppendLine(EscapeValue(item.Value));
        }

        File.WriteAllText(EnvFilePath, builder.ToString(), Encoding.UTF8);
    }

    private static Dictionary<string, string> LoadValues()
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(EnvFilePath))
        {
            return values;
        }

        foreach (string rawLine in File.ReadLines(EnvFilePath))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
            {
                line = line[7..].TrimStart();
            }

            int separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            string key = line[..separator].Trim();
            string value = line[(separator + 1)..].Trim();

            if (value.Length >= 2 &&
                ((value[0] == '"' && value[^1] == '"') ||
                 (value[0] == '\'' && value[^1] == '\'')))
            {
                value = value[1..^1];
            }

            values[key] = value;
        }

        return values;
    }

    private static string EscapeValue(string value)
    {
        if (value.Any(char.IsWhiteSpace) || value.Contains('"') || value.Contains('#'))
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        return value;
    }
}
