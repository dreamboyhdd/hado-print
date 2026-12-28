using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Printing;
using System.Runtime.InteropServices;

namespace HadoPrint
{
    public static class WinSpoolHelper
    {
        private const int PRINTER_ATTRIBUTE_SHARED = 0x00000008;
        private const int PRINTER_ATTRIBUTE_WORK_OFFLINE = 0x00000400;

        private const int PRINTER_STATUS_PAUSED = 0x00000001;
        private const int PRINTER_STATUS_ERROR = 0x00000002;
        private const int PRINTER_STATUS_PENDING_DELETION = 0x00000004;
        private const int PRINTER_STATUS_PAPER_JAM = 0x00000008;
        private const int PRINTER_STATUS_PAPER_OUT = 0x00000010;
        private const int PRINTER_STATUS_MANUAL_FEED = 0x00000020;
        private const int PRINTER_STATUS_PAPER_PROBLEM = 0x00000040;
        private const int PRINTER_STATUS_OFFLINE = 0x00000080;
        private const int PRINTER_STATUS_IO_ACTIVE = 0x00000100;
        private const int PRINTER_STATUS_BUSY = 0x00000200;
        private const int PRINTER_STATUS_PRINTING = 0x00000400;
        private const int PRINTER_STATUS_OUTPUT_BIN_FULL = 0x00000800;
        private const int PRINTER_STATUS_NOT_AVAILABLE = 0x00001000;
        private const int PRINTER_STATUS_WAITING = 0x00002000;
        private const int PRINTER_STATUS_PROCESSING = 0x00004000;
        private const int PRINTER_STATUS_INITIALIZING = 0x00008000;
        private const int PRINTER_STATUS_WARMING_UP = 0x00010000;
        private const int PRINTER_STATUS_TONER_LOW = 0x00020000;
        private const int PRINTER_STATUS_NO_TONER = 0x00040000;
        private const int PRINTER_STATUS_USER_INTERVENTION = 0x00100000;
        private const int PRINTER_STATUS_OUT_OF_MEMORY = 0x00200000;
        private const int PRINTER_STATUS_DOOR_OPEN = 0x00400000;

        private const int JOB_CONTROL_PAUSE = 1;
        private const int JOB_CONTROL_RESUME = 2;
        private const int JOB_CONTROL_CANCEL = 3;
        private const int JOB_CONTROL_RESTART = 4;
        private const int JOB_CONTROL_DELETE = 5;

        private const int JOB_STATUS_PAUSED = 0x00000001;
        private const int JOB_STATUS_ERROR = 0x00000002;
        private const int JOB_STATUS_DELETING = 0x00000004;
        private const int JOB_STATUS_SPOOLING = 0x00000008;
        private const int JOB_STATUS_PRINTING = 0x00000010;
        private const int JOB_STATUS_OFFLINE = 0x00000020;
        private const int JOB_STATUS_PAPEROUT = 0x00000040;
        private const int JOB_STATUS_PRINTED = 0x00000080;
        private const int JOB_STATUS_DELETED = 0x00000100;
        private const int JOB_STATUS_BLOCKED_DEVQ = 0x00000200;
        private const int JOB_STATUS_USER_INTERVENTION = 0x00000400;
        private const int JOB_STATUS_RESTART = 0x00000800;

        private const int PRINTER_CONTROL_PAUSE = 1;
        private const int PRINTER_CONTROL_RESUME = 2;
        private const int PRINTER_CONTROL_PURGE = 3;

        private const uint PRINTER_ACCESS_USE = 0x00000008;
        private const uint PRINTER_ACCESS_ADMINISTER = 0x00000004;
        private const uint PRINTER_ALL_ACCESS = 0x000F000C;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PRINTER_DEFAULTS
        {
            public IntPtr pDatatype;
            public IntPtr pDevMode;
            public uint DesiredAccess;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DOC_INFO_1
        {
            public string pDocName;
            public string pOutputFile;
            public string pDataType;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PRINTER_INFO_2
        {
            public string pServerName;
            public string pPrinterName;
            public string pShareName;
            public string pPortName;
            public string pDriverName;
            public string pComment;
            public string pLocation;
            public IntPtr pDevMode;
            public string pSepFile;
            public string pPrintProcessor;
            public string pDatatype;
            public string pParameters;
            public IntPtr pSecurityDescriptor;
            public uint Attributes;
            public uint Priority;
            public uint DefaultPriority;
            public uint StartTime;
            public uint UntilTime;
            public uint Status;
            public uint cJobs;
            public uint AveragePPM;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SYSTEMTIME
        {
            public ushort wYear;
            public ushort wMonth;
            public ushort wDayOfWeek;
            public ushort wDay;
            public ushort wHour;
            public ushort wMinute;
            public ushort wSecond;
            public ushort wMilliseconds;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct JOB_INFO_1
        {
            public uint JobId;
            public string pPrinterName;
            public string pMachineName;
            public string pUserName;
            public string pDocument;
            public string pDatatype;
            public string pStatus;
            public uint Status;
            public uint Priority;
            public uint Position;
            public uint TotalPages;
            public uint PagesPrinted;
            public SYSTEMTIME Submitted;
        }

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, IntPtr pDefault);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, ref PRINTER_DEFAULTS pDefault);

        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool ClosePrinter(IntPtr hPrinter);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetPrinter(IntPtr hPrinter, uint Level, IntPtr pPrinter, uint cbBuf, out uint pcbNeeded);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumJobs(IntPtr hPrinter, uint FirstJob, uint NoJobs, uint Level, IntPtr pJob, uint cbBuf, out uint pcbNeeded, out uint pcReturned);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetJob(IntPtr hPrinter, uint JobId, uint Level, IntPtr pJob, uint Command);

        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool SetPrinter(IntPtr hPrinter, uint Level, IntPtr pPrinter, uint Command);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool StartDocPrinter(IntPtr hPrinter, uint level, ref DOC_INFO_1 di);

        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool EndDocPrinter(IntPtr hPrinter);

        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool StartPagePrinter(IntPtr hPrinter);

        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool EndPagePrinter(IntPtr hPrinter);

        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool WritePrinter(IntPtr hPrinter, IntPtr pBytes, uint dwCount, out uint dwWritten);

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZEL
        {
            public int cx;
            public int cy;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECTL
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FORM_INFO_1
        {
            public uint Flags; // 0 = USER, 1 = BUILTIN, 2 = PRINTER
            public string pName;
            public SIZEL Size;
            public RECTL ImageableArea;
        }

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumForms(IntPtr hPrinter, uint Level, IntPtr pForm, uint cbBuf, out uint pcbNeeded, out uint pcReturned);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int DeviceCapabilities(string pDevice, string pPort, short fwCapability, IntPtr pOutput, IntPtr pDevMode);

        public class DriverPaperInfo
        {
            public short RawId { get; set; }
            public string Name { get; set; }
            public double WidthMm { get; set; }
            public double HeightMm { get; set; }
            public bool IsCustom
            {
                get
                {
                    string n = (Name ?? "").Trim().ToLowerInvariant();
                    return n == "custom" || n.Contains("user defined") || n.Contains("tùy chỉnh");
                }
            }
        }

        public static List<DriverPaperInfo> ListDriverPaperSizes(string printerName)
        {
            List<DriverPaperInfo> list = new List<DriverPaperInfo>();
            if (string.IsNullOrEmpty(printerName)) printerName = GetDefaultPrinterName();
            if (string.IsNullOrEmpty(printerName)) return list;

            try
            {
                int n = DeviceCapabilities(printerName, "", 16, IntPtr.Zero, IntPtr.Zero); // DC_PAPERNAMES
                if (n <= 0 || n > 1000) return list;

                IntPtr namesPtr = Marshal.AllocHGlobal(n * 64 * 2);
                IntPtr idsPtr = Marshal.AllocHGlobal(n * 2);
                IntPtr sizesPtr = Marshal.AllocHGlobal(n * 8);
                try
                {
                    int nNames = DeviceCapabilities(printerName, "", 16, namesPtr, IntPtr.Zero);
                    int nIds = DeviceCapabilities(printerName, "", 2, idsPtr, IntPtr.Zero);      // DC_PAPERS
                    int nSizes = DeviceCapabilities(printerName, "", 3, sizesPtr, IntPtr.Zero);  // DC_PAPERSIZE
                    int count = Math.Min(nNames, n);
                    for (int i = 0; i < count; i++)
                    {
                        DriverPaperInfo dp = new DriverPaperInfo();
                        dp.Name = Marshal.PtrToStringUni(new IntPtr(namesPtr.ToInt64() + i * 128), 64).TrimEnd('\0');
                        dp.RawId = (i < nIds) ? Marshal.ReadInt16(idsPtr, i * 2) : (short)0;
                        if (i < nSizes)
                        {
                            dp.WidthMm = Math.Round(Marshal.ReadInt32(sizesPtr, i * 8) / 10.0, 1);
                            dp.HeightMm = Math.Round(Marshal.ReadInt32(sizesPtr, i * 8 + 4) / 10.0, 1);
                        }
                        list.Add(dp);
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(namesPtr);
                    Marshal.FreeHGlobal(idsPtr);
                    Marshal.FreeHGlobal(sizesPtr);
                }
            }
            catch { }
            return list;
        }

        public class WindowsFormInfo
        {
            public string Name { get; set; }
            public double WidthMm { get; set; }
            public double HeightMm { get; set; }
            public uint Flags { get; set; }
            public string KindText
            {
                get
                {
                    if (Flags == 0) return "Tự tạo (User)";
                    if (Flags == 1) return "Hệ thống (Built-in)";
                    return "Driver máy in";
                }
            }
            public bool IsUserForm { get { return Flags == 0; } }
        }

        public static List<WindowsFormInfo> ListWindowsForms(string printerName)
        {
            List<WindowsFormInfo> list = new List<WindowsFormInfo>();
            if (string.IsNullOrEmpty(printerName)) printerName = GetDefaultPrinterName();
            if (string.IsNullOrEmpty(printerName)) return list;

            IntPtr hPrinter;
            if (!OpenPrinter(printerName, out hPrinter, IntPtr.Zero)) return list;
            try
            {
                uint needed = 0;
                uint returned = 0;
                EnumForms(hPrinter, 1, IntPtr.Zero, 0, out needed, out returned);
                if (needed == 0) return list;

                IntPtr buf = Marshal.AllocHGlobal((int)needed);
                try
                {
                    if (EnumForms(hPrinter, 1, buf, needed, out needed, out returned))
                    {
                        int sz = Marshal.SizeOf(typeof(FORM_INFO_1));
                        for (int i = 0; i < returned; i++)
                        {
                            IntPtr ptr = new IntPtr(buf.ToInt64() + i * sz);
                            FORM_INFO_1 fi = (FORM_INFO_1)Marshal.PtrToStructure(ptr, typeof(FORM_INFO_1));
                            WindowsFormInfo wf = new WindowsFormInfo();
                            wf.Name = fi.pName ?? "";
                            wf.WidthMm = Math.Round(fi.Size.cx / 1000.0, 1);
                            wf.HeightMm = Math.Round(fi.Size.cy / 1000.0, 1);
                            wf.Flags = fi.Flags;
                            list.Add(wf);
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }
            }
            catch { }
            finally
            {
                ClosePrinter(hPrinter);
            }
            return list;
        }

        public static string GetDefaultPrinterName()
        {
            try
            {
                PrinterSettings ps = new PrinterSettings();
                return ps.PrinterName ?? "";
            }
            catch
            {
                return "";
            }
        }

        public static List<PrinterInfoDto> ListPrinters()
        {
            List<PrinterInfoDto> result = new List<PrinterInfoDto>();
            string defaultName = GetDefaultPrinterName();

            try
            {
                foreach (string name in PrinterSettings.InstalledPrinters)
                {
                    PrinterInfoDto dto = GetPrinterInfo(name);
                    if (dto != null)
                    {
                        dto.IsDefault = string.Equals(name, defaultName, StringComparison.OrdinalIgnoreCase);
                        result.Add(dto);
                    }
                }
            }
            catch { }

            return result;
        }

        public static PrinterInfoDto GetPrinterInfo(string printerName)
        {
            if (string.IsNullOrEmpty(printerName)) return null;

            PrinterInfoDto dto = new PrinterInfoDto();
            dto.Name = printerName;
            dto.StatusText = "Không rõ";
            dto.StatusLevel = "warn";

            IntPtr hPrinter;
            if (!OpenPrinter(printerName, out hPrinter, IntPtr.Zero))
            {
                dto.StatusText = "Không truy cập được";
                dto.StatusLevel = "error";
                dto.HasError = true;
                return dto;
            }

            try
            {
                uint needed = 0;
                GetPrinter(hPrinter, 2, IntPtr.Zero, 0, out needed);
                if (needed > 0)
                {
                    IntPtr buffer = Marshal.AllocHGlobal((int)needed);
                    try
                    {
                        if (GetPrinter(hPrinter, 2, buffer, needed, out needed))
                        {
                            PRINTER_INFO_2 info = (PRINTER_INFO_2)Marshal.PtrToStructure(buffer, typeof(PRINTER_INFO_2));
                            dto.ShareName = info.pShareName ?? "";
                            dto.DriverName = info.pDriverName ?? "";
                            dto.PortName = info.pPortName ?? "";
                            dto.IsShared = (info.Attributes & PRINTER_ATTRIBUTE_SHARED) != 0;
                            bool attrOffline = (info.Attributes & PRINTER_ATTRIBUTE_WORK_OFFLINE) != 0;
                            dto.StatusCode = (int)info.Status;
                            dto.ActiveJobs = (int)info.cJobs;
                            dto.IsOffline = attrOffline || (info.Status & PRINTER_STATUS_OFFLINE) != 0 || (info.Status & PRINTER_STATUS_NOT_AVAILABLE) != 0;
                            dto.IsPaused = (info.Status & PRINTER_STATUS_PAUSED) != 0;

                            string combined = (dto.Name + " " + dto.DriverName).ToLowerInvariant();
                            dto.IsThermalGuess =
                                combined.Contains("xprinter") ||
                                combined.Contains("rongta") ||
                                combined.Contains("thermal") ||
                                combined.Contains("pos") ||
                                combined.Contains("receipt") ||
                                combined.Contains("xp-") ||
                                combined.Contains("rp") ||
                                combined.Contains("tsc") ||
                                combined.Contains("gprinter") ||
                                combined.Contains("hprt") ||
                                combined.Contains("bixolon") ||
                                combined.Contains("zebra") ||
                                combined.Contains("zywell") ||
                                combined.Contains("k80") ||
                                combined.Contains("58") ||
                                combined.Contains("80");

                            BuildStatusLabel(info.Status, attrOffline, (int)info.cJobs, dto);
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buffer);
                    }
                }

                // Read default paper size reported by the driver (for syncing PC Ctrl+P printer)
                try
                {
                    PrinterSettings ps = new PrinterSettings();
                    ps.PrinterName = printerName;
                    if (ps.IsValid && ps.DefaultPageSettings != null && ps.DefaultPageSettings.PaperSize != null)
                    {
                        PaperSize pz = ps.DefaultPageSettings.PaperSize;
                        dto.DefaultPaperName = pz.PaperName ?? "";
                        dto.DefaultPaperWidthMm = Math.Round(pz.Width / 100.0 * 25.4, 1);
                        dto.DefaultPaperHeightMm = Math.Round(pz.Height / 100.0 * 25.4, 1);
                    }
                }
                catch { }
            }
            catch (Exception ex)
            {
                dto.StatusText = "Lỗi: " + ex.Message;
                dto.StatusLevel = "error";
                dto.HasError = true;
            }
            finally
            {
                ClosePrinter(hPrinter);
            }

            return dto;
        }

        private static void BuildStatusLabel(uint status, bool attrOffline, int jobs, PrinterInfoDto dto)
        {
            List<string> notes = new List<string>();
            bool error = false;
            bool warn = false;
            bool busy = false;

            if ((status & PRINTER_STATUS_PAPER_OUT) != 0) { notes.Add("Hết giấy"); error = true; }
            if ((status & PRINTER_STATUS_PAPER_JAM) != 0) { notes.Add("Kẹt giấy"); error = true; }
            if ((status & PRINTER_STATUS_DOOR_OPEN) != 0) { notes.Add("Mở nắp máy in"); error = true; }
            if ((status & PRINTER_STATUS_PAPER_PROBLEM) != 0) { notes.Add("Lỗi giấy"); error = true; }
            if ((status & PRINTER_STATUS_NO_TONER) != 0) { notes.Add("Hết mực/ruy-băng"); error = true; }
            if ((status & PRINTER_STATUS_OUTPUT_BIN_FULL) != 0) { notes.Add("Khay đầy"); warn = true; }
            if ((status & PRINTER_STATUS_USER_INTERVENTION) != 0) { notes.Add("Cần kiểm tra máy in"); error = true; }
            if ((status & PRINTER_STATUS_ERROR) != 0) { notes.Add("Lỗi máy in"); error = true; }
            if ((status & PRINTER_STATUS_OUT_OF_MEMORY) != 0) { notes.Add("Đầy bộ nhớ"); error = true; }
            if ((status & PRINTER_STATUS_TONER_LOW) != 0) { notes.Add("Sắp hết mực"); warn = true; }
            if (attrOffline || (status & PRINTER_STATUS_OFFLINE) != 0 || (status & PRINTER_STATUS_NOT_AVAILABLE) != 0)
            {
                notes.Add("Ngoại tuyến (Offline)");
                error = true;
            }
            if ((status & PRINTER_STATUS_PAUSED) != 0) { notes.Add("Đang tạm dừng"); warn = true; }
            if ((status & PRINTER_STATUS_MANUAL_FEED) != 0) { notes.Add("Chờ nạp giấy"); warn = true; }
            if ((status & PRINTER_STATUS_PRINTING) != 0 || (status & PRINTER_STATUS_PROCESSING) != 0 || (status & PRINTER_STATUS_IO_ACTIVE) != 0)
            {
                notes.Add("Đang in...");
                busy = true;
            }
            else if ((status & PRINTER_STATUS_BUSY) != 0)
            {
                notes.Add("Đang bận");
                busy = true;
            }
            else if ((status & PRINTER_STATUS_INITIALIZING) != 0 || (status & PRINTER_STATUS_WARMING_UP) != 0)
            {
                notes.Add("Đang khởi động");
                busy = true;
            }
            else if ((status & PRINTER_STATUS_WAITING) != 0)
            {
                notes.Add("Đang chờ");
                busy = true;
            }

            if (notes.Count == 0)
            {
                if (jobs > 0)
                {
                    dto.StatusText = string.Format("Đang xử lý ({0} lệnh)", jobs);
                    dto.StatusLevel = "busy";
                }
                else
                {
                    dto.StatusText = "Sẵn sàng";
                    dto.StatusLevel = "ok";
                }
                dto.HasError = false;
                return;
            }

            dto.StatusText = string.Join(" • ", notes.ToArray());
            dto.HasError = error;
            if (error) dto.StatusLevel = "error";
            else if (warn) dto.StatusLevel = "warn";
            else if (busy) dto.StatusLevel = "busy";
            else dto.StatusLevel = "ok";
        }

        public static List<PrintJobDto> GetSpoolerJobs(string printerName)
        {
            List<PrintJobDto> jobs = new List<PrintJobDto>();
            if (string.IsNullOrEmpty(printerName)) return jobs;

            IntPtr hPrinter;
            if (!OpenPrinter(printerName, out hPrinter, IntPtr.Zero)) return jobs;

            try
            {
                uint needed = 0;
                uint returned = 0;
                EnumJobs(hPrinter, 0, 128, 1, IntPtr.Zero, 0, out needed, out returned);
                if (needed == 0) return jobs;

                IntPtr buffer = Marshal.AllocHGlobal((int)needed);
                try
                {
                    if (EnumJobs(hPrinter, 0, 128, 1, buffer, needed, out needed, out returned))
                    {
                        int structSize = Marshal.SizeOf(typeof(JOB_INFO_1));
                        for (int i = 0; i < returned; i++)
                        {
                            IntPtr ptr = new IntPtr(buffer.ToInt64() + i * structSize);
                            JOB_INFO_1 ji = (JOB_INFO_1)Marshal.PtrToStructure(ptr, typeof(JOB_INFO_1));

                            PrintJobDto dto = new PrintJobDto();
                            dto.Id = "spool-" + printerName.GetHashCode().ToString("X") + "-" + ji.JobId;
                            dto.SpoolerJobId = (int)ji.JobId;
                            dto.Source = "Windows / Ctrl+P";
                            string machine = (ji.pMachineName ?? "").TrimStart('\\');
                            string user = ji.pUserName ?? "";
                            dto.ClientName = string.IsNullOrEmpty(machine) ? user : (string.IsNullOrEmpty(user) ? machine : machine + " (" + user + ")");
                            dto.PrinterName = printerName;
                            dto.DocumentName = string.IsNullOrEmpty(ji.pDocument) ? "(Tài liệu không tên)" : ji.pDocument;
                            dto.JobType = "spooler";
                            dto.Pages = (int)ji.TotalPages;
                            dto.Copies = 1;
                            dto.IsSpoolerOnly = true;
                            dto.CanCancel = (ji.Status & JOB_STATUS_DELETING) == 0 && (ji.Status & JOB_STATUS_DELETED) == 0;
                            dto.CanReprint = false;
                            dto.CreatedAt = FormatSystemTime(ji.Submitted);

                            if ((ji.Status & JOB_STATUS_DELETING) != 0 || (ji.Status & JOB_STATUS_DELETED) != 0)
                            {
                                dto.Status = "Cancelled";
                                dto.StatusMessage = "Đang hủy...";
                            }
                            else if ((ji.Status & JOB_STATUS_ERROR) != 0 || (ji.Status & JOB_STATUS_PAPEROUT) != 0 || (ji.Status & JOB_STATUS_OFFLINE) != 0 || (ji.Status & JOB_STATUS_BLOCKED_DEVQ) != 0 || (ji.Status & JOB_STATUS_USER_INTERVENTION) != 0)
                            {
                                dto.Status = "Failed";
                                dto.StatusMessage = DescribeJobStatus(ji.Status, ji.pStatus);
                            }
                            else if ((ji.Status & JOB_STATUS_PRINTING) != 0 || (ji.Status & JOB_STATUS_SPOOLING) != 0)
                            {
                                dto.Status = "Printing";
                                dto.StatusMessage = DescribeJobStatus(ji.Status, ji.pStatus);
                            }
                            else if ((ji.Status & JOB_STATUS_PRINTED) != 0)
                            {
                                dto.Status = "Completed";
                                dto.StatusMessage = "Đã gửi ra máy in";
                            }
                            else
                            {
                                dto.Status = "Queued";
                                dto.StatusMessage = DescribeJobStatus(ji.Status, ji.pStatus);
                            }

                            jobs.Add(dto);
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            catch { }
            finally
            {
                ClosePrinter(hPrinter);
            }

            return jobs;
        }

        private static string DescribeJobStatus(uint status, string pStatus)
        {
            List<string> list = new List<string>();
            if ((status & JOB_STATUS_PAPEROUT) != 0) list.Add("Hết giấy");
            if ((status & JOB_STATUS_OFFLINE) != 0) list.Add("Offline");
            if ((status & JOB_STATUS_ERROR) != 0) list.Add("Lỗi");
            if ((status & JOB_STATUS_BLOCKED_DEVQ) != 0) list.Add("Bị chặn");
            if ((status & JOB_STATUS_USER_INTERVENTION) != 0) list.Add("Cần kiểm tra");
            if ((status & JOB_STATUS_PAUSED) != 0) list.Add("Tạm dừng");
            if ((status & JOB_STATUS_SPOOLING) != 0) list.Add("Đang nạp dữ liệu");
            if ((status & JOB_STATUS_PRINTING) != 0) list.Add("Đang in");
            if (list.Count > 0) return string.Join(", ", list.ToArray());
            if (!string.IsNullOrEmpty(pStatus)) return pStatus;
            return "Đang chờ in";
        }

        private static string FormatSystemTime(SYSTEMTIME st)
        {
            try
            {
                if (st.wYear == 0) return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                DateTime utc = new DateTime(st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond, DateTimeKind.Utc);
                return utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
            }
            catch
            {
                return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            }
        }

        public static bool CancelSpoolerJob(string printerName, int jobId, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(printerName) || jobId <= 0)
            {
                error = "Thông tin lệnh in không hợp lệ.";
                return false;
            }

            IntPtr hPrinter;
            PRINTER_DEFAULTS defaults = new PRINTER_DEFAULTS();
            defaults.DesiredAccess = PRINTER_ALL_ACCESS;

            if (!OpenPrinter(printerName, out hPrinter, ref defaults))
            {
                // Fallback try default access
                if (!OpenPrinter(printerName, out hPrinter, IntPtr.Zero))
                {
                    error = "Không mở được máy in (" + new Win32Exception(Marshal.GetLastWin32Error()).Message + ")";
                    return false;
                }
            }

            try
            {
                if (SetJob(hPrinter, (uint)jobId, 0, IntPtr.Zero, JOB_CONTROL_CANCEL))
                {
                    return true;
                }
                if (SetJob(hPrinter, (uint)jobId, 0, IntPtr.Zero, JOB_CONTROL_DELETE))
                {
                    return true;
                }
                error = "Không thể hủy lệnh in (" + new Win32Exception(Marshal.GetLastWin32Error()).Message + ")";
                return false;
            }
            finally
            {
                ClosePrinter(hPrinter);
            }
        }

        public static bool PausePrinter(string printerName, bool pause, out string error)
        {
            error = "";
            IntPtr hPrinter;
            PRINTER_DEFAULTS defaults = new PRINTER_DEFAULTS();
            defaults.DesiredAccess = PRINTER_ACCESS_ADMINISTER;
            if (!OpenPrinter(printerName, out hPrinter, ref defaults))
            {
                error = "Cần quyền Administrator hoặc không mở được máy in.";
                return false;
            }
            try
            {
                uint cmd = pause ? (uint)PRINTER_CONTROL_PAUSE : (uint)PRINTER_CONTROL_RESUME;
                if (!SetPrinter(hPrinter, 0, IntPtr.Zero, cmd))
                {
                    error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
                    return false;
                }
                return true;
            }
            finally
            {
                ClosePrinter(hPrinter);
            }
        }

        public static bool PurgePrinter(string printerName, out string error)
        {
            error = "";
            IntPtr hPrinter;
            PRINTER_DEFAULTS defaults = new PRINTER_DEFAULTS();
            defaults.DesiredAccess = PRINTER_ACCESS_ADMINISTER;
            if (!OpenPrinter(printerName, out hPrinter, ref defaults))
            {
                error = "Cần quyền Administrator để xóa toàn bộ hàng đợi Windows.";
                return false;
            }
            try
            {
                if (!SetPrinter(hPrinter, 0, IntPtr.Zero, PRINTER_CONTROL_PURGE))
                {
                    error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
                    return false;
                }
                return true;
            }
            finally
            {
                ClosePrinter(hPrinter);
            }
        }

        public static bool SendRawBytes(string printerName, string documentName, byte[] bytes, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(printerName))
            {
                error = "Chưa chọn máy in.";
                return false;
            }
            if (bytes == null || bytes.Length == 0)
            {
                error = "Dữ liệu in rỗng.";
                return false;
            }

            IntPtr hPrinter;
            if (!OpenPrinter(printerName, out hPrinter, IntPtr.Zero))
            {
                error = "Không mở được máy in: " + new Win32Exception(Marshal.GetLastWin32Error()).Message;
                return false;
            }

            try
            {
                DOC_INFO_1 di = new DOC_INFO_1();
                di.pDocName = string.IsNullOrEmpty(documentName) ? "Hado Print RAW Job" : documentName;
                di.pDataType = "RAW";

                if (!StartDocPrinter(hPrinter, 1, ref di))
                {
                    error = "StartDocPrinter thất bại: " + new Win32Exception(Marshal.GetLastWin32Error()).Message;
                    return false;
                }
                try
                {
                    if (!StartPagePrinter(hPrinter))
                    {
                        error = "StartPagePrinter thất bại: " + new Win32Exception(Marshal.GetLastWin32Error()).Message;
                        return false;
                    }
                    try
                    {
                        IntPtr pUnmanagedBytes = Marshal.AllocCoTaskMem(bytes.Length);
                        try
                        {
                            Marshal.Copy(bytes, 0, pUnmanagedBytes, bytes.Length);
                            uint written = 0;
                            if (!WritePrinter(hPrinter, pUnmanagedBytes, (uint)bytes.Length, out written))
                            {
                                error = "WritePrinter thất bại: " + new Win32Exception(Marshal.GetLastWin32Error()).Message;
                                return false;
                            }
                            return written == bytes.Length;
                        }
                        finally
                        {
                            Marshal.FreeCoTaskMem(pUnmanagedBytes);
                        }
                    }
                    finally
                    {
                        EndPagePrinter(hPrinter);
                    }
                }
                finally
                {
                    EndDocPrinter(hPrinter);
                }
            }
            finally
            {
                ClosePrinter(hPrinter);
            }
        }
    }
}
