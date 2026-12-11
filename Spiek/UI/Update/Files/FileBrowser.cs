using Spiek.Devices;

namespace Spiek.UI.Update.Files
{
    public class FileBrowser
    {
        private MetaQuest metaQuest;

        public FileBrowser(MetaQuest metaQuest)
        {
            this.metaQuest = metaQuest;
        }

        public async Task<string[]> ListFiles(string path)
        {
            string? output = await metaQuest.SendCommandAsync($"shell ls -p \"{path}\"", dontDisconnectIfIncorrect: true);
            if (string.IsNullOrWhiteSpace(output))
                return Array.Empty<string>();

            return output
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.TrimEnd('\r'))
                .Where(l => l.Length > 0)
                .ToArray();
        }

        public async Task DownloadFile(string devicePath, string desktopPath)
        {
            if (!Directory.Exists(desktopPath))
            {
                Console.WriteLine($"[Spiek] Downloading File... The Desktop path did not exist, so it was created. {desktopPath}");
                Directory.CreateDirectory(desktopPath);
            }
            string? output = await metaQuest.SendCommandAsync($"pull \"{devicePath}\" \"{desktopPath}\"", dontDisconnectIfIncorrect: true);
        }
    }
}