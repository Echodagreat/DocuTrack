using System.IO;
using System.Text.Json;

namespace DocuTrack.Desktop.Services;

/// <summary>
/// Desktop client configuration. The API address lives in appsettings.json beside
/// the executable, so it is never hard-coded into the screens.
/// </summary>
public sealed class AppSettings
{
    public const string DefaultApiBaseUrl = "https://localhost:7126";

    public string ApiBaseUrl { get; set; } = DefaultApiBaseUrl;

    public int RequestTimeoutSeconds { get; set; } = 30;

    public static AppSettings Load()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (!File.Exists(path))
            {
                return new AppSettings();
            }

            var settings = JsonSerializer.Deserialize<AppSettings>(
                File.ReadAllText(path),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));

            if (settings is null || string.IsNullOrWhiteSpace(settings.ApiBaseUrl))
            {
                return new AppSettings();
            }

            settings.ApiBaseUrl = settings.ApiBaseUrl.Trim().TrimEnd('/');
            return settings;
        }
        catch
        {
            // A broken optional config file must never prevent the login window from opening.
            return new AppSettings();
        }
    }
}
