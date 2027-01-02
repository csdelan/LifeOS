using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using LifeOs.Desktop.Docking;

namespace LifeOs.Desktop;

internal enum StripTheme
{
    Hearth,
    Night,
    Windows,
}

/// <summary>Where the strip sits and how it looks on this computer: Chris wants a rail on one and a top bar on another.</summary>
internal sealed record StripSettings(
    DockEdge Edge = DockEdge.Right, string? Device = null, StripTheme Theme = StripTheme.Night, string Server = StripSettings.Staging,
    int NudgeMinutes = 90, int PickHour = StripSettings.MidMorning)
{
    /// <summary>When Windows asks for the day's objectives, if none is picked; 0 is never.</summary>
    public const int MidMorning = 10;

    /// <summary>Where Chris's LifeOS runs until production is set up.</summary>
    public const string Staging = "https://lifeos-mz55-staging.fly.dev/";

    /// <summary>How long a timer runs before Windows asks about it; null is never.</summary>
    [JsonIgnore]
    public TimeSpan? NudgeAfter => NudgeMinutes > 0 ? TimeSpan.FromMinutes(NudgeMinutes) : null;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    /// <summary>Under .lifeos, never AppData, which the Claude desktop app redirects for what it starts.</summary>
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".lifeos", "desktop.json");

    /// <summary>The LifeOS to talk to: over https, or plain http to this computer only, since it's sent the sign-in.</summary>
    [JsonIgnore]
    public Uri ServerAddress => Uri.TryCreate(Server.TrimEnd('/') + "/", UriKind.Absolute, out Uri? at)
        && (at.Scheme == Uri.UriSchemeHttps || (at.Scheme == Uri.UriSchemeHttp && at.IsLoopback))
            ? at
            : new Uri(Staging);

    public static StripSettings Load(string path)
    {
        try
        {
            StripSettings? saved = JsonSerializer.Deserialize<StripSettings>(File.ReadAllText(path), Json);
            return saved is not null && Enum.IsDefined(saved.Edge) && Enum.IsDefined(saved.Theme) && saved.Server is not null ? saved : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The strip still moved; it only won't remember this next time.
        }
    }
}
