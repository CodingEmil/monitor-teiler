using System.Text.Json;
using MonitorTeiler.Core;

namespace MonitorTeiler;

internal sealed record MonitorProfile(Resolution? MainOverride, DisplayMode? VerifiedMode);

internal sealed record Settings(string DisplayName, string DisplayId, Resolution Size,
    bool DetectTeams, DisplayMode? VerifiedMode, Resolution? MainOverride = null,
    Dictionary<string, MonitorProfile>? Profiles = null, bool AspectOnly = false, bool StartWithWindows = true)
{
    private static string Key(string name, string id) => id.Length > 0 ? id : name;

    public MonitorProfile Profile(Display display)
    {
        var key = Key(display.Name, display.Id);
        if (key == Key(DisplayName, DisplayId)) return new(MainOverride, VerifiedMode);
        return Profiles?.GetValueOrDefault(key) ?? new(null, null);
    }

    public Settings WithProfile(Display display, MonitorProfile profile, bool select = false)
    {
        var profiles = new Dictionary<string, MonitorProfile>(Profiles ?? []);
        var current = Key(DisplayName, DisplayId);
        var key = Key(display.Name, display.Id);
        if (select || current == key || current.Length == 0)
        {
            if (current.Length > 0 && current != key) profiles[current] = new(MainOverride, VerifiedMode);
            profiles.Remove(key);
            return this with { DisplayName = display.Name, DisplayId = display.Id, Profiles = profiles,
                MainOverride = profile.MainOverride, VerifiedMode = profile.VerifiedMode };
        }
        profiles[key] = profile;
        return this with { Profiles = profiles };
    }

    public static readonly Settings Default = new("", "", new(1920, 1080), true, null, AspectOnly: true);
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorTeiler");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    public static Settings Load()
    {
        try
        {
            var value = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath));
            if (value is not null && value.DisplayName is not null && value.DisplayId is not null &&
                value.Size.Width > 0 && value.Size.Height > 0)
                return value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return Default;
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(this));
        File.Move(tempPath, FilePath, overwrite: true);
    }
}
