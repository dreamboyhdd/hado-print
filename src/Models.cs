using System;
using System.Collections.Generic;
using System.Drawing;

namespace HadoPrint
{
    public static class AppMeta
    {
        public const string AppName = "Hado Print";
        public const string AppVersion = "1.0.3";
        public const string GitHubRepo = "dreamboyhdd/hado-print";
    }

    public enum AppMode
    {
        Server = 0, // Laptop cam may in USB
        Client = 1  // PC dieu khien tu xa qua LAN
    }

    public enum JobStatus
    {
        Queued = 0,
        Printing = 1,
        Completed = 2,
        Cancelled = 3,
        Failed = 4
    }

    public class PaperPreset
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public double WidthMm { get; set; }
        public double HeightMm { get; set; }
        public bool IsContinuousRoll { get; set; }

        public PaperPreset() { }

        public PaperPreset(string id, string name, double widthMm, double heightMm, bool isRoll)
        {
            Id = id;
            Name = name;
            WidthMm = widthMm;
            HeightMm = heightMm;
            IsContinuousRoll = isRoll;
        }

        public override string ToString()
        {
            return Name;
        }

        public static List<PaperPreset> GetDefaults()
        {
            List<PaperPreset> list = new List<PaperPreset>();
            list.Add(new PaperPreset("r80", "Cuộn hóa đơn 80mm (K80)", 80, 0, true));
            list.Add(new PaperPreset("r58", "Cuộn hóa đơn 58mm (K58)", 58, 0, true));
            list.Add(new PaperPreset("a7", "Vận đơn 74 x 105 mm (A7 - XP-80C)", 74, 105, false));
            list.Add(new PaperPreset("a6", "Tem vận chuyển 100 x 150 mm (A6)", 100, 150, false));
            list.Add(new PaperPreset("l75x100", "Tem vận chuyển 75 x 100 mm", 75, 100, false));
            list.Add(new PaperPreset("l50x30", "Tem mã vạch 50 x 30 mm", 50, 30, false));
            list.Add(new PaperPreset("l40x30", "Tem mã vạch 40 x 30 mm", 40, 30, false));
            list.Add(new PaperPreset("l35x22", "Tem giá 35 x 22 mm", 35, 22, false));
            list.Add(new PaperPreset("a5", "Khổ A5 (148 x 210 mm)", 148, 210, false));
            list.Add(new PaperPreset("a4", "Khổ A4 (210 x 297 mm)", 210, 297, false));
            list.Add(new PaperPreset("custom", "Tùy chỉnh kích thước (mm)...", 80, 100, false));
            return list;
        }
    }

    public class PaperProfileDto
    {
        public string Name { get; set; }
        public double WidthMm { get; set; }
        public double HeightMm { get; set; }
        public bool IsContinuousRoll { get; set; }
        public string UpdatedAt { get; set; }
        public string SavedBy { get; set; }

        public PaperProfileDto()
        {
            Name = "";
            WidthMm = 74;
            HeightMm = 105;
            IsContinuousRoll = false;
            UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            SavedBy = "";
        }

        public override string ToString()
        {
            if (IsContinuousRoll || HeightMm <= 0)
                return string.Format("{0} ({1:0.#} mm - cuộn)", Name, WidthMm);
            return string.Format("{0} ({1:0.#} × {2:0.#} mm)", Name, WidthMm, HeightMm);
        }
    }

    public class PaperProfilesPayload
    {
        public List<PaperProfileDto> Profiles { get; set; }
        public string ActiveProfileName { get; set; }
    }

    public class PrintOptions
    {
        public string PrinterName { get; set; }
        public double PaperWidthMm { get; set; }
        public double PaperHeightMm { get; set; } // 0 = auto for continuous roll
        public bool IsContinuousRoll { get; set; }
        public int Copies { get; set; }
        public bool Landscape { get; set; }
        public int RotateDegrees { get; set; } // 0, 90, 180, 270
        public bool FitToPage { get; set; }
        public int MarginMm { get; set; }
        public int Dpi { get; set; }
        public bool ConvertToMono { get; set; }
        public bool UseDithering { get; set; }
        public int Threshold { get; set; } // 0-255
        public int PageFrom { get; set; } // 1-based, 0 = all
        public int PageTo { get; set; }   // 1-based, 0 = all
        public string PageRangeSpec { get; set; } // e.g. "1,3-5,8" (overrides PageFrom/PageTo when non-empty)
        public string PageSubset { get; set; } // "all", "odd", "even"
        public bool ReversePages { get; set; }
        public bool Collate { get; set; } // true = 1,2,3 then 1,2,3
        public string ScaleMode { get; set; } // "fit", "none", "reduce", "custom"
        public int CustomScalePercent { get; set; } // 10..400
        public bool AutoCenter { get; set; }
        public bool AutoRotate { get; set; }
        public string OrientationMode { get; set; } // "auto", "portrait", "landscape"
        public bool ChoosePaperByPdfSize { get; set; }
        public bool Grayscale { get; set; }
        public bool AutoCut { get; set; } // Extra ESC/POS cut command (disabled by default to avoid double-cut with Windows driver)
        public bool UseEscPosRaster { get; set; } // Send GS v 0 raster directly (fixes blank pages on receipt printers)
        public float TextFontSize { get; set; }
        public bool TextBold { get; set; }
        public string TextAlign { get; set; } // left, center, right
        public string HeaderText { get; set; }
        public string FooterText { get; set; }

        public PrintOptions()
        {
            PrinterName = "";
            PaperWidthMm = 80;
            PaperHeightMm = 0;
            IsContinuousRoll = true;
            Copies = 1;
            Landscape = false;
            RotateDegrees = 0;
            FitToPage = true;
            MarginMm = 1;
            Dpi = 203;
            ConvertToMono = false;
            UseDithering = false;
            Threshold = 150;
            PageFrom = 0;
            PageTo = 0;
            PageRangeSpec = "";
            PageSubset = "all";
            ReversePages = false;
            Collate = true;
            ScaleMode = "fit";
            CustomScalePercent = 100;
            AutoCenter = true;
            AutoRotate = false;
            OrientationMode = "auto";
            ChoosePaperByPdfSize = false;
            Grayscale = false;
            AutoCut = false;
            UseEscPosRaster = false;
            TextFontSize = 10f;
            TextBold = false;
            TextAlign = "left";
            HeaderText = "";
            FooterText = "";
        }
    }

    public class PrinterInfoDto
    {
        public string Name { get; set; }
        public string ShareName { get; set; }
        public string DriverName { get; set; }
        public string PortName { get; set; }
        public bool IsShared { get; set; }
        public bool IsDefault { get; set; }
        public bool IsOffline { get; set; }
        public bool IsPaused { get; set; }
        public bool HasError { get; set; }
        public int StatusCode { get; set; }
        public string StatusText { get; set; }
        public string StatusLevel { get; set; } // ok, busy, warn, error
        public int ActiveJobs { get; set; }
        public bool IsThermalGuess { get; set; }
        public string DefaultPaperName { get; set; }
        public double DefaultPaperWidthMm { get; set; }
        public double DefaultPaperHeightMm { get; set; }
    }

    public class PrintJobDto
    {
        public string Id { get; set; }
        public int SpoolerJobId { get; set; }
        public string Source { get; set; } // "App", "PC Remote", "Ctrl+P / Spooler", "TCP 9100"
        public string ClientName { get; set; }
        public string PrinterName { get; set; }
        public string DocumentName { get; set; }
        public string JobType { get; set; } // "file", "text", "raw", "spooler"
        public string FileExt { get; set; }
        public string StoredFilePath { get; set; } // server-side only (cleared in JSON API if needed)
        public string RawTextContent { get; set; }
        public PrintOptions Options { get; set; }
        public int Pages { get; set; }
        public int Copies { get; set; }
        public string Status { get; set; } // Queued, Printing, Completed, Cancelled, Failed
        public string StatusMessage { get; set; }
        public string CreatedAt { get; set; }
        public string CompletedAt { get; set; }
        public long FileSizeBytes { get; set; }
        public bool IsSpoolerOnly { get; set; }
        public bool CanCancel { get; set; }
        public bool CanReprint { get; set; }
    }

    public class ServerStatusDto
    {
        public string AppVersion { get; set; }
        public string HostName { get; set; }
        public string LocalIp { get; set; }
        public List<string> AllIps { get; set; }
        public int HttpPort { get; set; }
        public int RawTcpPort { get; set; }
        public bool RawTcpRunning { get; set; }
        public bool AuthRequired { get; set; }
        public string SelectedPrinter { get; set; }
        public PrinterInfoDto SelectedPrinterInfo { get; set; }
        public List<PrinterInfoDto> Printers { get; set; }
        public int QueueCount { get; set; }
        public int HistoryCount { get; set; }
        public string ServerTime { get; set; }
        public List<PaperProfileDto> PaperProfiles { get; set; }
        public string ActivePaperProfileName { get; set; }
    }

    public class DiscoveryResponseDto
    {
        public string Magic { get; set; }
        public string HostName { get; set; }
        public string Ip { get; set; }
        public int HttpPort { get; set; }
        public int RawTcpPort { get; set; }
        public string PrinterName { get; set; }
        public string PrinterStatus { get; set; }
        public bool AuthRequired { get; set; }
    }

    public class ApiResponse<T>
    {
        public bool Ok { get; set; }
        public string Message { get; set; }
        public T Data { get; set; }
    }

    public class AppConfig
    {
        public int Mode { get; set; } // 0 = Server (Laptop), 1 = Client (PC)
        public string SelectedPrinter { get; set; }
        public string ServerHost { get; set; }
        public int HttpPort { get; set; }
        public int RawTcpPort { get; set; }
        public int DiscoveryPort { get; set; }
        public bool EnableRawTcpServer { get; set; }
        public string AuthPin { get; set; }
        public bool StartMinimized { get; set; }
        public bool CloseToTray { get; set; }
        public bool SaveHistoryFiles { get; set; }
        public int MaxHistoryItems { get; set; }
        public string LastPaperPresetId { get; set; }
        public double CustomWidthMm { get; set; }
        public double CustomHeightMm { get; set; }
        public bool DefaultConvertMono { get; set; }
        public bool DefaultDithering { get; set; }
        public int DefaultThreshold { get; set; }
        public int DefaultDpi { get; set; }
        public bool DefaultFitToPage { get; set; }
        public int DefaultMarginMm { get; set; }
        public bool AutoCutAfterPrint { get; set; }
        public bool UseEscPosRaster { get; set; }
        public int ConfigVersion { get; set; }
        public bool EnableWatchFolder { get; set; }
        public string WatchFolderPath { get; set; }
        public bool AutoCheckUpdate { get; set; }
        public bool AutoDownloadUpdate { get; set; }
        public string GitHubRepo { get; set; }
        public List<PaperProfileDto> PaperProfiles { get; set; }
        public string ActivePaperProfileName { get; set; }
        public bool SyncPaperSaveToServer { get; set; }
        public bool SyncPaperApplyLaptopPrinter { get; set; }
        public bool SyncPaperSaveToClient { get; set; }
        public bool SyncPaperApplyPcPrinter { get; set; }

        public AppConfig()
        {
            Mode = (int)AppMode.Server;
            SelectedPrinter = "";
            ServerHost = "127.0.0.1";
            HttpPort = 9105;
            RawTcpPort = 9100;
            DiscoveryPort = 9106;
            EnableRawTcpServer = true;
            AuthPin = "";
            StartMinimized = false;
            CloseToTray = true;
            SaveHistoryFiles = true;
            MaxHistoryItems = 200;
            LastPaperPresetId = "r80";
            CustomWidthMm = 80;
            CustomHeightMm = 100;
            DefaultConvertMono = false;
            DefaultDithering = false;
            DefaultThreshold = 150;
            DefaultDpi = 203;
            DefaultFitToPage = true;
            DefaultMarginMm = 1;
            AutoCutAfterPrint = false;
            UseEscPosRaster = false;
            ConfigVersion = 2;
            EnableWatchFolder = false;
            WatchFolderPath = "";
            AutoCheckUpdate = true;
            AutoDownloadUpdate = true;
            GitHubRepo = AppMeta.GitHubRepo;
            PaperProfiles = new List<PaperProfileDto>();
            PaperProfiles.Add(new PaperProfileDto() { Name = "74 x 105 mm (A7)", WidthMm = 74, HeightMm = 105, IsContinuousRoll = false, SavedBy = "Mặc định" });
            ActivePaperProfileName = "74 x 105 mm (A7)";
            SyncPaperSaveToServer = true;
            SyncPaperApplyLaptopPrinter = true;
            SyncPaperSaveToClient = true;
            SyncPaperApplyPcPrinter = true;
        }
    }
}
