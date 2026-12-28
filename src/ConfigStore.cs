using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HadoPrint
{
    public class ConfigStore
    {
        private readonly object _lock = new object();
        public string BaseDir { get; private set; }
        public string ConfigPath { get; private set; }
        public string HistoryPath { get; private set; }
        public string JobsDir { get; private set; }

        public ConfigStore()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            // Use portable folder next to exe if writable, otherwise %AppData%\Hado Print
            if (IsDirectoryWritable(exeDir))
            {
                BaseDir = Path.Combine(exeDir, "HadoPrint_Data");
            }
            else
            {
                BaseDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Hado Print");
            }

            try
            {
                Directory.CreateDirectory(BaseDir);
            }
            catch
            {
                BaseDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Hado Print");
                Directory.CreateDirectory(BaseDir);
            }

            JobsDir = Path.Combine(BaseDir, "jobs");
            Directory.CreateDirectory(JobsDir);
            ConfigPath = Path.Combine(BaseDir, "config.json");
            HistoryPath = Path.Combine(BaseDir, "history.json");

            // Migrate legacy PrintBridge_Data once if present next to exe
            TryMigrateLegacyData(exeDir);
        }

        private void TryMigrateLegacyData(string exeDir)
        {
            try
            {
                if (File.Exists(ConfigPath)) return;
                string legacyDir = Path.Combine(exeDir, "PrintBridge_Data");
                if (!Directory.Exists(legacyDir)) return;
                string legacyCfg = Path.Combine(legacyDir, "config.json");
                if (File.Exists(legacyCfg)) File.Copy(legacyCfg, ConfigPath, false);
                string legacyHist = Path.Combine(legacyDir, "history.json");
                if (File.Exists(legacyHist) && !File.Exists(HistoryPath)) File.Copy(legacyHist, HistoryPath, false);
            }
            catch { }
        }

        private static bool IsDirectoryWritable(string dir)
        {
            try
            {
                string test = Path.Combine(dir, ".write_test_" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(test, "ok");
                File.Delete(test);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public AppConfig LoadConfig()
        {
            lock (_lock)
            {
                try
                {
                    if (File.Exists(ConfigPath))
                    {
                        string text = File.ReadAllText(ConfigPath, Encoding.UTF8);
                        AppConfig cfg = JsonHelper.Deserialize<AppConfig>(text);
                        if (cfg != null)
                        {
                            if (cfg.HttpPort <= 0 || cfg.HttpPort > 65535) cfg.HttpPort = 9105;
                            if (cfg.RawTcpPort <= 0 || cfg.RawTcpPort > 65535) cfg.RawTcpPort = 9100;
                            if (cfg.DiscoveryPort <= 0 || cfg.DiscoveryPort > 65535) cfg.DiscoveryPort = 9106;
                            if (cfg.MaxHistoryItems <= 0) cfg.MaxHistoryItems = 200;
                            if (cfg.DefaultDpi <= 0) cfg.DefaultDpi = 203;
                            if (cfg.DefaultThreshold <= 0 || cfg.DefaultThreshold > 255) cfg.DefaultThreshold = 150;
                            if (cfg.PaperProfiles == null) cfg.PaperProfiles = new List<PaperProfileDto>();
                            if (cfg.PaperProfiles.Count == 0)
                            {
                                cfg.PaperProfiles.Add(new PaperProfileDto() { Name = "74 x 105 mm (A7)", WidthMm = 74, HeightMm = 105, IsContinuousRoll = false, SavedBy = "Mặc định" });
                            }
                            if (string.IsNullOrEmpty(cfg.ActivePaperProfileName))
                            {
                                cfg.ActivePaperProfileName = cfg.PaperProfiles[0].Name;
                            }
                            // Upgrade v1..v5 config: slender threshold 155 + ESC/POS + auto-length + 10 templates
                            if (text.IndexOf("\"ConfigVersion\"", StringComparison.OrdinalIgnoreCase) < 0 || cfg.ConfigVersion < 6)
                            {
                                cfg.AutoCutAfterPrint = true;
                                cfg.UseEscPosRaster = true;
                                cfg.CustomWidthMm = 72;
                                cfg.CustomHeightMm = 0;
                                cfg.DefaultThreshold = 155;
                                cfg.ConfigVersion = 6;
                                HtmlTemplateEngine.WriteDefaultTemplates(this, true);
                                SaveConfig(cfg);
                            }
                            return cfg;
                        }
                    }
                }
                catch { }
                return new AppConfig();
            }
        }

        public void SaveConfig(AppConfig cfg)
        {
            lock (_lock)
            {
                try
                {
                    string json = JsonHelper.Serialize(cfg);
                    File.WriteAllText(ConfigPath, json, Encoding.UTF8);
                }
                catch { }
            }
        }

        public List<PrintJobDto> LoadHistory()
        {
            lock (_lock)
            {
                try
                {
                    if (File.Exists(HistoryPath))
                    {
                        string text = File.ReadAllText(HistoryPath, Encoding.UTF8);
                        List<PrintJobDto> list = JsonHelper.Deserialize<List<PrintJobDto>>(text);
                        if (list != null) return list;
                    }
                }
                catch { }
                return new List<PrintJobDto>();
            }
        }

        public void SaveHistory(List<PrintJobDto> history, int maxItems)
        {
            lock (_lock)
            {
                try
                {
                    if (maxItems < 20) maxItems = 20;
                    if (history.Count > maxItems)
                    {
                        // Trim oldest
                        List<PrintJobDto> trimmed = new List<PrintJobDto>();
                        int start = history.Count - maxItems;
                        for (int i = 0; i < start; i++)
                        {
                            TryDeleteFile(history[i].StoredFilePath);
                        }
                        for (int i = start; i < history.Count; i++)
                        {
                            trimmed.Add(history[i]);
                        }
                        history = trimmed;
                    }
                    string json = JsonHelper.Serialize(history);
                    File.WriteAllText(HistoryPath, json, Encoding.UTF8);
                }
                catch { }
            }
        }

        public string SaveJobFile(byte[] data, string ext)
        {
            string safeExt = SanitizeExtension(ext);
            string fileName = DateTime.Now.ToString("yyyyMMdd_HHmmss_") + Guid.NewGuid().ToString("N").Substring(0, 8) + safeExt;
            string fullPath = Path.Combine(JobsDir, fileName);
            File.WriteAllBytes(fullPath, data);
            return fullPath;
        }

        public static string SanitizeExtension(string ext)
        {
            if (string.IsNullOrEmpty(ext)) return ".bin";
            ext = ext.Trim().ToLowerInvariant();
            if (!ext.StartsWith(".")) ext = "." + ext;
            switch (ext)
            {
                case ".pdf":
                case ".png":
                case ".jpg":
                case ".jpeg":
                case ".bmp":
                case ".gif":
                case ".tif":
                case ".tiff":
                case ".txt":
                case ".log":
                case ".csv":
                case ".prn":
                case ".bin":
                case ".raw":
                case ".esc":
                case ".tspl":
                case ".zpl":
                    return ext;
                default:
                    return ".bin";
            }
        }

        public static void TryDeleteFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }
    }
}
