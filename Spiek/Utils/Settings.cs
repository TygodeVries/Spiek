using System.Text.Json;

namespace Spiek.Utils
{
    public sealed class Settings
    {

        private static readonly Lazy<Settings> _instance =
            new(() => Load());

        private static readonly string SettingsPath =
            Path.Combine(
                AppContext.BaseDirectory,
                "Resources",
                "settings.json");

        public static Settings Instance => _instance.Value;

        public string DropboxPath { get; set; } = "none";

        public string SrcpyLaunchArguments { get; set; } =
            "--stay-awake --keep-active --no-audio -b 6M " +
            "--crop %width%:%height%:%x%:%y% " +
            "--video-codec=h264 --max-size=400 --max-fps=20 " +
            "--window-title \"Quest\" -s %addr%";

        public List<DeviceInfo> Devices { get; set; } = new()
        {
            new DeviceInfo()
        };

        public Settings()
        {
        }

        private static Settings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                {
                    var settings = new Settings();
                    settings.Save();
                    return settings;
                }

                var json = File.ReadAllText(SettingsPath);

                int index = json.IndexOf('\\');

                if (index >= 0)
                {
                    int line = json[..index].Count(c => c == '\n') + 1;
                    int lastNewLine = json.LastIndexOf('\n', index);
                    int column = index - lastNewLine;

                    Console.WriteLine(
                        $"[Spiek] Warning: Possible escape character in settings '\\' at line {line}, column {column}. Use forward slashes instead."
                    );
                }

                return JsonSerializer.Deserialize<Settings>(json)
                       ?? new Settings();
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Spiek] Failed to load Settings.Json in resources/Settings.json because: " + ex);
                throw new Exception("Failed to load settings.");
            }
        }

        public void Save()
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            var json = JsonSerializer.Serialize(this, options);
            File.WriteAllText(SettingsPath, json);
        }
    }

    public class DeviceInfo
    {
        public string DeviceId { get; set; } = "example";
        public string Name { get; set; } = "The Exampler";
        public string HexColor { get; set; } = "#FF00FF";
    }
}
