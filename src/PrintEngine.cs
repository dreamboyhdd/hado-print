using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Threading;

namespace HadoPrint
{
    public class PrintEngine
    {
        private readonly ConfigStore _store;
        private readonly AppConfig _config;
        private readonly object _lock = new object();
        private readonly List<PrintJobDto> _activeQueue = new List<PrintJobDto>();
        private readonly List<PrintJobDto> _history = new List<PrintJobDto>();
        private readonly AutoResetEvent _signal = new AutoResetEvent(false);
        private readonly Dictionary<string, CancellationTokenSource> _cancelTokens = new Dictionary<string, CancellationTokenSource>();
        private Thread _worker;
        private volatile bool _running;

        public event Action StateChanged;

        public PrintEngine(ConfigStore store, AppConfig config)
        {
            _store = store;
            _config = config;
            List<PrintJobDto> loaded = _store.LoadHistory();
            if (loaded != null) _history.AddRange(loaded);
        }

        public void Start()
        {
            if (_running) return;
            _running = true;
            _worker = new Thread(WorkerLoop);
            _worker.IsBackground = true;
            _worker.Name = "HadoPrintWorker";
            _worker.Start();
        }

        public void Stop()
        {
            _running = false;
            _signal.Set();
            try
            {
                if (_worker != null && _worker.IsAlive) _worker.Join(1500);
            }
            catch { }
        }

        public PrintJobDto EnqueueFileJob(string fileName, string fileExt, byte[] fileBytes, PrintOptions options, string source, string clientName)
        {
            if (options == null) options = new PrintOptions();
            if (string.IsNullOrEmpty(options.PrinterName)) options.PrinterName = _config.SelectedPrinter;
            if (string.IsNullOrEmpty(options.PrinterName)) options.PrinterName = WinSpoolHelper.GetDefaultPrinterName();
            if (options.Copies <= 0) options.Copies = 1;
            if (options.Copies > 99) options.Copies = 99;

            string ext = ConfigStore.SanitizeExtension(fileExt);
            string savedPath = _store.SaveJobFile(fileBytes, ext);

            PrintJobDto job = new PrintJobDto();
            job.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
            job.Source = string.IsNullOrEmpty(source) ? "App" : source;
            job.ClientName = string.IsNullOrEmpty(clientName) ? Environment.MachineName : clientName;
            job.PrinterName = options.PrinterName;
            job.DocumentName = string.IsNullOrEmpty(fileName) ? ("TaiLieu" + ext) : fileName;
            job.FileExt = ext;
            job.StoredFilePath = savedPath;
            job.FileSizeBytes = fileBytes.Length;
            job.Options = options;
            job.Copies = options.Copies;
            job.Pages = 1;
            job.Status = "Queued";
            job.StatusMessage = "Đang chờ trong hàng đợi";
            job.CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            job.CanCancel = true;
            job.CanReprint = true;

            if (PdfAndImageRenderer.IsPdfExtension(ext))
            {
                job.JobType = "file";
                int pc = PdfAndImageRenderer.GetPdfPageCount(savedPath);
                if (pc > 0) job.Pages = pc;
            }
            else if (PdfAndImageRenderer.IsImageExtension(ext))
            {
                job.JobType = "file";
            }
            else if (PdfAndImageRenderer.IsTextExtension(ext))
            {
                job.JobType = "text";
                try
                {
                    job.RawTextContent = Encoding.UTF8.GetString(fileBytes);
                }
                catch { job.RawTextContent = ""; }
            }
            else
            {
                job.JobType = "raw";
            }

            lock (_lock)
            {
                _activeQueue.Add(job);
                _cancelTokens[job.Id] = new CancellationTokenSource();
            }

            _signal.Set();
            NotifyChanged();
            return CloneJobForClient(job);
        }

        public PrintJobDto EnqueueTextJob(string docName, string text, PrintOptions options, string source, string clientName)
        {
            if (options == null) options = new PrintOptions();
            if (string.IsNullOrEmpty(options.PrinterName)) options.PrinterName = _config.SelectedPrinter;
            if (string.IsNullOrEmpty(options.PrinterName)) options.PrinterName = WinSpoolHelper.GetDefaultPrinterName();
            if (options.Copies <= 0) options.Copies = 1;
            if (options.Copies > 99) options.Copies = 99;

            PrintJobDto job = new PrintJobDto();
            job.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
            job.Source = string.IsNullOrEmpty(source) ? "App" : source;
            job.ClientName = string.IsNullOrEmpty(clientName) ? Environment.MachineName : clientName;
            job.PrinterName = options.PrinterName;
            job.DocumentName = string.IsNullOrEmpty(docName) ? "In nhanh văn bản" : docName;
            job.JobType = "text";
            job.FileExt = ".txt";
            job.RawTextContent = text ?? "";
            job.FileSizeBytes = Encoding.UTF8.GetByteCount(job.RawTextContent);
            job.Options = options;
            job.Copies = options.Copies;
            job.Pages = 1;
            job.Status = "Queued";
            job.StatusMessage = "Đang chờ trong hàng đợi";
            job.CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            job.CanCancel = true;
            job.CanReprint = true;

            lock (_lock)
            {
                _activeQueue.Add(job);
                _cancelTokens[job.Id] = new CancellationTokenSource();
            }

            _signal.Set();
            NotifyChanged();
            return CloneJobForClient(job);
        }

        public PrintJobDto EnqueueRawJob(string docName, byte[] rawBytes, string printerName, string source, string clientName)
        {
            return EnqueueRawJob(docName, rawBytes, printerName, source, clientName, _config.AutoCutAfterPrint);
        }

        public PrintJobDto EnqueueRawJob(string docName, byte[] rawBytes, string printerName, string source, string clientName, bool autoCut)
        {
            if (string.IsNullOrEmpty(printerName)) printerName = _config.SelectedPrinter;
            if (string.IsNullOrEmpty(printerName)) printerName = WinSpoolHelper.GetDefaultPrinterName();

            string savedPath = _store.SaveJobFile(rawBytes, ".prn");

            PrintJobDto job = new PrintJobDto();
            job.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
            job.Source = string.IsNullOrEmpty(source) ? "TCP 9100" : source;
            job.ClientName = string.IsNullOrEmpty(clientName) ? "LAN" : clientName;
            job.PrinterName = printerName;
            job.DocumentName = string.IsNullOrEmpty(docName) ? "Lệnh in RAW (ESC/POS)" : docName;
            job.JobType = "raw";
            job.FileExt = ".prn";
            job.StoredFilePath = savedPath;
            job.FileSizeBytes = rawBytes.Length;
            job.Options = new PrintOptions();
            job.Options.PrinterName = printerName;
            job.Options.AutoCut = autoCut;
            job.Copies = 1;
            job.Pages = 1;
            job.Status = "Queued";
            job.StatusMessage = "Đang chờ chuyển tới máy in";
            job.CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            job.CanCancel = true;
            job.CanReprint = true;

            lock (_lock)
            {
                _activeQueue.Add(job);
                _cancelTokens[job.Id] = new CancellationTokenSource();
            }

            _signal.Set();
            NotifyChanged();
            return CloneJobForClient(job);
        }

        public List<PrintJobDto> GetQueue(string printerFilter)
        {
            List<PrintJobDto> result = new List<PrintJobDto>();
            lock (_lock)
            {
                foreach (PrintJobDto j in _activeQueue)
                {
                    result.Add(CloneJobForClient(j));
                }
            }

            string targetPrinter = !string.IsNullOrEmpty(printerFilter) ? printerFilter : _config.SelectedPrinter;
            if (!string.IsNullOrEmpty(targetPrinter))
            {
                List<PrintJobDto> spoolJobs = WinSpoolHelper.GetSpoolerJobs(targetPrinter);
                result.AddRange(spoolJobs);
            }
            return result;
        }

        public List<PrintJobDto> GetHistory()
        {
            List<PrintJobDto> result = new List<PrintJobDto>();
            lock (_lock)
            {
                for (int i = _history.Count - 1; i >= 0; i--)
                {
                    result.Add(CloneJobForClient(_history[i]));
                }
            }
            return result;
        }

        public int GetQueueCount()
        {
            int count;
            lock (_lock)
            {
                count = _activeQueue.Count;
            }
            if (!string.IsNullOrEmpty(_config.SelectedPrinter))
            {
                PrinterInfoDto info = WinSpoolHelper.GetPrinterInfo(_config.SelectedPrinter);
                if (info != null) count += info.ActiveJobs;
            }
            return count;
        }

        public int GetHistoryCount()
        {
            lock (_lock)
            {
                return _history.Count;
            }
        }

        public bool CancelJob(string jobId, string printerName, int spoolerJobId, out string message)
        {
            message = "";
            if (spoolerJobId > 0 && !string.IsNullOrEmpty(printerName))
            {
                string err;
                bool ok = WinSpoolHelper.CancelSpoolerJob(printerName, spoolerJobId, out err);
                message = ok ? "Đã hủy lệnh in trong Windows Spooler." : err;
                NotifyChanged();
                return ok;
            }

            if (string.IsNullOrEmpty(jobId))
            {
                message = "Thiếu mã lệnh in.";
                return false;
            }

            // Check if it's a spooler pseudo-id passed without spoolerJobId
            if (jobId.StartsWith("spool-"))
            {
                string[] parts = jobId.Split('-');
                int parsedId;
                if (parts.Length >= 3 && int.TryParse(parts[2], out parsedId))
                {
                    string target = !string.IsNullOrEmpty(printerName) ? printerName : _config.SelectedPrinter;
                    string err;
                    bool ok = WinSpoolHelper.CancelSpoolerJob(target, parsedId, out err);
                    message = ok ? "Đã hủy lệnh in Windows." : err;
                    NotifyChanged();
                    return ok;
                }
            }

            lock (_lock)
            {
                for (int i = 0; i < _activeQueue.Count; i++)
                {
                    PrintJobDto j = _activeQueue[i];
                    if (j.Id == jobId)
                    {
                        CancellationTokenSource cts;
                        if (_cancelTokens.TryGetValue(jobId, out cts))
                        {
                            try { cts.Cancel(); } catch { }
                        }

                        if (j.Status == "Queued")
                        {
                            j.Status = "Cancelled";
                            j.StatusMessage = "Đã hủy bởi người dùng";
                            j.CompletedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                            j.CanCancel = false;
                            _activeQueue.RemoveAt(i);
                            _cancelTokens.Remove(jobId);
                            AddToHistoryLocked(j);
                            message = "Đã hủy lệnh in đang chờ.";
                        }
                        else
                        {
                            j.StatusMessage = "Đang yêu cầu hủy...";
                            message = "Đã gửi yêu cầu hủy lệnh đang in.";
                        }
                        NotifyChanged();
                        return true;
                    }
                }
            }

            message = "Không tìm thấy lệnh in trong hàng đợi (có thể đã in xong).";
            return false;
        }

        public PrintJobDto ReprintJob(string historyJobId, out string message)
        {
            message = "";
            PrintJobDto original = null;
            lock (_lock)
            {
                foreach (PrintJobDto j in _history)
                {
                    if (j.Id == historyJobId)
                    {
                        original = j;
                        break;
                    }
                }
            }

            if (original == null)
            {
                message = "Không tìm thấy lệnh in trong lịch sử.";
                return null;
            }

            if (original.JobType == "text")
            {
                PrintOptions opts = CloneOptions(original.Options);
                opts.PrinterName = !string.IsNullOrEmpty(_config.SelectedPrinter) ? _config.SelectedPrinter : opts.PrinterName;
                message = "Đã thêm vào hàng đợi để in lại.";
                return EnqueueTextJob(original.DocumentName + " (In lại)", original.RawTextContent, opts, "In lại", Environment.MachineName);
            }
            else if (!string.IsNullOrEmpty(original.StoredFilePath) && File.Exists(original.StoredFilePath))
            {
                byte[] bytes = File.ReadAllBytes(original.StoredFilePath);
                PrintOptions opts = CloneOptions(original.Options);
                opts.PrinterName = !string.IsNullOrEmpty(_config.SelectedPrinter) ? _config.SelectedPrinter : opts.PrinterName;
                message = "Đã thêm vào hàng đợi để in lại.";
                if (original.JobType == "raw")
                {
                    return EnqueueRawJob(original.DocumentName + " (In lại)", bytes, opts.PrinterName, "In lại", Environment.MachineName);
                }
                return EnqueueFileJob(original.DocumentName + " (In lại)", original.FileExt, bytes, opts, "In lại", Environment.MachineName);
            }

            message = "Tệp gốc của lệnh in này đã bị xóa hoặc không được lưu.";
            return null;
        }

        public void ClearHistory()
        {
            lock (_lock)
            {
                foreach (PrintJobDto j in _history)
                {
                    ConfigStore.TryDeleteFile(j.StoredFilePath);
                }
                _history.Clear();
                _store.SaveHistory(_history, _config.MaxHistoryItems);
            }
            NotifyChanged();
        }

        private void AddToHistoryLocked(PrintJobDto job)
        {
            if (!_config.SaveHistoryFiles && !string.IsNullOrEmpty(job.StoredFilePath))
            {
                ConfigStore.TryDeleteFile(job.StoredFilePath);
                job.StoredFilePath = "";
                job.CanReprint = (job.JobType == "text");
            }
            _history.Add(job);
            _store.SaveHistory(_history, _config.MaxHistoryItems);
        }

        private void WorkerLoop()
        {
            while (_running)
            {
                PrintJobDto nextJob = null;
                CancellationToken token = CancellationToken.None;

                lock (_lock)
                {
                    if (_activeQueue.Count > 0)
                    {
                        nextJob = _activeQueue[0];
                        nextJob.Status = "Printing";
                        nextJob.StatusMessage = "Đang xử lý & gửi ra máy in...";
                        CancellationTokenSource cts;
                        if (_cancelTokens.TryGetValue(nextJob.Id, out cts))
                        {
                            token = cts.Token;
                        }
                    }
                }

                if (nextJob == null)
                {
                    _signal.WaitOne(500);
                    continue;
                }

                NotifyChanged();

                try
                {
                    ExecuteJob(nextJob, token);
                    if (token.IsCancellationRequested)
                    {
                        nextJob.Status = "Cancelled";
                        nextJob.StatusMessage = "Đã hủy";
                    }
                    else
                    {
                        nextJob.Status = "Completed";
                        if (string.IsNullOrEmpty(nextJob.StatusMessage) || nextJob.StatusMessage.StartsWith("Đang "))
                            nextJob.StatusMessage = "In thành công";
                    }
                }
                catch (OperationCanceledException)
                {
                    nextJob.Status = "Cancelled";
                    nextJob.StatusMessage = "Đã hủy";
                }
                catch (Exception ex)
                {
                    nextJob.Status = "Failed";
                    nextJob.StatusMessage = "Lỗi: " + ex.Message;
                }
                finally
                {
                    nextJob.CompletedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    nextJob.CanCancel = false;
                    lock (_lock)
                    {
                        _activeQueue.Remove(nextJob);
                        CancellationTokenSource cts;
                        if (_cancelTokens.TryGetValue(nextJob.Id, out cts))
                        {
                            cts.Dispose();
                            _cancelTokens.Remove(nextJob.Id);
                        }
                        AddToHistoryLocked(nextJob);
                    }
                    NotifyChanged();
                }
            }
        }

        private void ExecuteJob(PrintJobDto job, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();

            string printer = !string.IsNullOrEmpty(job.PrinterName) ? job.PrinterName : _config.SelectedPrinter;
            if (string.IsNullOrEmpty(printer)) printer = WinSpoolHelper.GetDefaultPrinterName();
            if (string.IsNullOrEmpty(printer)) throw new Exception("Chưa có máy in nào được chọn.");

            PrintOptions opts = job.Options ?? new PrintOptions();
            opts.PrinterName = printer;

            if (job.JobType == "raw")
            {
                byte[] rawBytes = File.ReadAllBytes(job.StoredFilePath);
                if (opts.AutoCut && ShouldAppendEscPosCut(rawBytes))
                {
                    byte[] cutCmd = new byte[] { 0x1B, 0x64, 0x03, 0x1D, 0x56, 0x42, 0x00 };
                    byte[] combined = new byte[rawBytes.Length + cutCmd.Length];
                    Buffer.BlockCopy(rawBytes, 0, combined, 0, rawBytes.Length);
                    Buffer.BlockCopy(cutCmd, 0, combined, rawBytes.Length, cutCmd.Length);
                    rawBytes = combined;
                }
                string err;
                if (!WinSpoolHelper.SendRawBytes(printer, job.DocumentName, rawBytes, out err))
                {
                    throw new Exception(err);
                }
                return;
            }

            List<Bitmap> pages = new List<Bitmap>();
            try
            {
                int dpi = opts.Dpi >= 150 ? opts.Dpi : 203;
                double wMm = opts.PaperWidthMm > 15 ? opts.PaperWidthMm : 80;
                int targetWidthPx = (int)Math.Round((wMm / 25.4) * dpi);

                if (job.JobType == "text")
                {
                    string text = job.RawTextContent ?? "";
                    if (string.IsNullOrEmpty(text.Trim('\0', '\f', '\r', '\n', ' ', '\t')))
                        throw new Exception("Bỏ qua lệnh rỗng (0 B) để không tốn giấy trắng.");
                    Bitmap textBmp = PdfAndImageRenderer.RenderTextToBitmap(text, opts);
                    Bitmap processed = PdfAndImageRenderer.ApplyRotateAndThermalFilter(textBmp, opts.RotateDegrees, opts.Grayscale, opts.ConvertToMono, opts.UseDithering, opts.Threshold);
                    textBmp.Dispose();
                    pages.Add(processed);
                }
                else if (PdfAndImageRenderer.IsPdfExtension(job.FileExt))
                {
                    List<Bitmap> rawPages = PdfAndImageRenderer.RenderPdfPages(job.StoredFilePath, Math.Max(targetWidthPx * 2, 600), 0, 0, token);
                    List<int> selectedIdx = ResolvePageIndices(rawPages.Count, opts);
                    foreach (int idx in selectedIdx)
                    {
                        token.ThrowIfCancellationRequested();
                        Bitmap rp = rawPages[idx];
                        int rot = opts.RotateDegrees;
                        if (opts.AutoRotate && ShouldAutoRotatePage(rp.Width, rp.Height, opts))
                            rot = (rot + 90) % 360;
                        Bitmap processed = PdfAndImageRenderer.ApplyRotateAndThermalFilter(rp, rot, opts.Grayscale, opts.ConvertToMono, opts.UseDithering, opts.Threshold);
                        pages.Add(processed);
                    }
                    foreach (Bitmap rp in rawPages) { try { rp.Dispose(); } catch { } }
                }
                else if (PdfAndImageRenderer.IsImageExtension(job.FileExt))
                {
                    using (Bitmap img = PdfAndImageRenderer.LoadImageSafe(job.StoredFilePath))
                    {
                        int rot = opts.RotateDegrees;
                        if (opts.AutoRotate && ShouldAutoRotatePage(img.Width, img.Height, opts))
                            rot = (rot + 90) % 360;
                        Bitmap processed = PdfAndImageRenderer.ApplyRotateAndThermalFilter(img, rot, opts.Grayscale, opts.ConvertToMono, opts.UseDithering, opts.Threshold);
                        pages.Add(processed);
                    }
                }
                else
                {
                    byte[] fallback = File.ReadAllBytes(job.StoredFilePath);
                    string err;
                    if (!WinSpoolHelper.SendRawBytes(printer, job.DocumentName, fallback, out err))
                        throw new Exception(err);
                    return;
                }

                if (pages.Count == 0)
                    throw new Exception("Không có trang nào để in.");

                // For continuous roll / auto-length templates, trim dead white margins on each page
                // so BOTH ESC/POS and Windows GDI cut right after the actual template content!
                if (opts.IsContinuousRoll || opts.PaperHeightMm <= 10)
                {
                    for (int pi = 0; pi < pages.Count; pi++)
                    {
                        Bitmap rawPg = pages[pi];
                        Bitmap tight = PdfAndImageRenderer.TrimWhiteMargins(rawPg, 238, 2);
                        if (tight != null && tight != rawPg)
                        {
                            pages[pi] = tight;
                            try { rawPg.Dispose(); } catch { }
                        }
                    }
                }

                long darkPx = 0;
                foreach (Bitmap bp in pages) darkPx += PdfAndImageRenderer.CountDarkPixels(bp, 220);
                if (darkPx == 0)
                {
                    throw new Exception("Bỏ qua: trang in hoàn toàn TRẮNG (0 px mực) — kiểm tra lại file PDF/driver.");
                }

                job.Pages = pages.Count;
                string modeLabel;

                if (opts.UseEscPosRaster)
                {
                    modeLabel = "ESC/POS Raster";
                    int thr = (opts.Threshold >= 100 && opts.Threshold <= 230) ? opts.Threshold : 155;
                    int feed = Math.Max(0, Math.Min(10, opts.FeedLinesAfterPrint));
                    byte[] escPosBytes = PdfAndImageRenderer.BuildEscPosRasterJob(
                        pages,
                        opts.PaperWidthMm > 15 ? opts.PaperWidthMm : 80,
                        opts.AutoCut,
                        feed,
                        thr,
                        opts.UseDithering);
                    int copies = opts.Copies > 0 ? opts.Copies : 1;
                    for (int c = 0; c < copies; c++)
                    {
                        token.ThrowIfCancellationRequested();
                        string err;
                        if (!WinSpoolHelper.SendRawBytes(printer, job.DocumentName, escPosBytes, out err))
                            throw new Exception(err);
                    }
                }
                else
                {
                    modeLabel = "Windows GDI";
                    PrintBitmaps(printer, job.DocumentName, pages, opts, token);
                    // Do NOT send a separate RAW "(Cut)" command after pd.Print()!
                    // Xprinter XP-80C / Rongta Windows drivers already cut automatically once per page;
                    // sending an extra RAW cut job causes a DOUBLE CUT with a blank strip in between.
                }

                job.StatusMessage = string.Format("Hoàn tất ({0} | {1}x{2}px | {3:N0} px mực)", modeLabel, pages[0].Width, pages[0].Height, darkPx);
                if (darkPx == 0)
                {
                    job.StatusMessage = "CẢNH BÁO: ảnh trang in hoàn toàn TRẮNG (0 px mực) — kiểm tra lại file PDF/ảnh gốc!";
                }
            }
            finally
            {
                foreach (Bitmap b in pages)
                {
                    try { b.Dispose(); } catch { }
                }
            }
        }

        public static bool ShouldAppendEscPosCut(byte[] data)
        {
            if (data == null || data.Length < 4) return false;
            // Skip TSPL/ZPL/EPL label commands (they are ASCII text commands and shouldn't get ESC/POS cut)
            int headLen = Math.Min(data.Length, 128);
            string head = Encoding.ASCII.GetString(data, 0, headLen).ToUpperInvariant();
            if (head.Contains("^XA") || head.Contains("SIZE ") || head.Contains("GAP ") || head.Contains("DIRECTION ") || head.Contains("PRINT 1") || head.StartsWith("N\r") || head.StartsWith("N\n"))
                return false;
            // Already contains GS V (0x1D 0x56), GS U (0x1D 0x55, used by XP-80C GPD), or ESC m / ESC i cut command?
            int start = Math.Max(0, data.Length - 512);
            for (int i = start; i < data.Length - 1; i++)
            {
                if (data[i] == 0x1D && (data[i + 1] == 0x56 || data[i + 1] == 0x55)) return false;
                if (data[i] == 0x1B && (data[i + 1] == 0x69 || data[i + 1] == 0x6D)) return false;
            }
            return true;
        }

        public static List<int> ResolvePageIndices(int totalPages, PrintOptions opts)
        {
            List<int> list = new List<int>();
            if (totalPages <= 0) return list;

            string spec = (opts != null ? (opts.PageRangeSpec ?? "") : "").Trim();
            if (!string.IsNullOrEmpty(spec))
            {
                string[] tokens = spec.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                HashSet<int> added = new HashSet<int>();
                foreach (string tok in tokens)
                {
                    int dash = tok.IndexOf('-');
                    if (dash > 0)
                    {
                        int a, b;
                        if (int.TryParse(tok.Substring(0, dash), out a) && int.TryParse(tok.Substring(dash + 1), out b))
                        {
                            if (a > b) { int t = a; a = b; b = t; }
                            for (int p = Math.Max(1, a); p <= Math.Min(totalPages, b); p++)
                            {
                                if (added.Add(p - 1)) list.Add(p - 1);
                            }
                        }
                    }
                    else
                    {
                        int single;
                        if (int.TryParse(tok, out single) && single >= 1 && single <= totalPages)
                        {
                            if (added.Add(single - 1)) list.Add(single - 1);
                        }
                    }
                }
            }
            else if (opts != null && (opts.PageFrom > 0 || opts.PageTo > 0))
            {
                int start = opts.PageFrom > 0 ? Math.Max(1, opts.PageFrom) : 1;
                int end = opts.PageTo > 0 ? Math.Min(totalPages, opts.PageTo) : totalPages;
                if (start > end) { start = 1; end = totalPages; }
                for (int p = start; p <= end; p++) list.Add(p - 1);
            }
            else
            {
                for (int p = 0; p < totalPages; p++) list.Add(p);
            }

            if (list.Count == 0)
            {
                for (int p = 0; p < totalPages; p++) list.Add(p);
            }

            string subset = (opts != null ? (opts.PageSubset ?? "all") : "all").ToLowerInvariant();
            if (subset == "odd")
            {
                list.RemoveAll(delegate(int idx) { return ((idx + 1) % 2) == 0; });
            }
            else if (subset == "even")
            {
                list.RemoveAll(delegate(int idx) { return ((idx + 1) % 2) == 1; });
            }

            if (opts != null && opts.ReversePages) list.Reverse();
            return list;
        }

        private static bool ShouldAutoRotatePage(int imgW, int imgH, PrintOptions opts)
        {
            bool imgLandscape = imgW > imgH;
            double pw = opts.PaperWidthMm > 15 ? opts.PaperWidthMm : 80;
            double ph = (opts.IsContinuousRoll || opts.PaperHeightMm <= 10) ? (pw * 1.4) : opts.PaperHeightMm;
            bool paperLandscape = opts.Landscape || (pw > ph);
            return imgLandscape != paperLandscape;
        }

        private void PrintBitmaps(string printerName, string docName, List<Bitmap> pages, PrintOptions opts, CancellationToken token)
        {
            int copies = opts.Copies > 0 ? opts.Copies : 1;

            // Build expanded page sequence honoring Collate
            List<Bitmap> sequence = new List<Bitmap>();
            if (opts.Collate || pages.Count <= 1)
            {
                for (int c = 0; c < copies; c++) sequence.AddRange(pages);
            }
            else
            {
                foreach (Bitmap bp in pages)
                {
                    for (int c = 0; c < copies; c++) sequence.Add(bp);
                }
            }

            int pageIndex = 0;
            using (PrintDocument pd = new PrintDocument())
            {
                pd.PrinterSettings.PrinterName = printerName;
                if (!pd.PrinterSettings.IsValid)
                    throw new Exception("Máy in '" + printerName + "' không hợp lệ hoặc chưa sẵn sàng.");

                pd.DocumentName = docName;
                pd.PrintController = new StandardPrintController();

                int widthHundredths = MmToHundredthsInch(opts.PaperWidthMm > 15 ? opts.PaperWidthMm : 80);
                int heightHundredths;
                if (opts.IsContinuousRoll || opts.PaperHeightMm <= 10)
                {
                    Bitmap first = sequence[0];
                    double ratio = (double)first.Height / Math.Max(1, first.Width);
                    double autoHeightMm = (opts.PaperWidthMm > 15 ? opts.PaperWidthMm : 80) * ratio + Math.Max(6, opts.MarginMm * 2);
                    if (autoHeightMm < 25) autoHeightMm = 25;
                    if (autoHeightMm > 760) autoHeightMm = 760;
                    heightHundredths = MmToHundredthsInch(autoHeightMm);
                }
                else
                {
                    heightHundredths = Math.Min(3000, MmToHundredthsInch(opts.PaperHeightMm));
                }

                // Prefer a REAL registered PaperSize from the printer driver instead of inventing
                // an unregistered "HadoPrintCustom" size (unregistered custom sizes cause XP-80C GDI
                // drivers to wrap the right edge back to the left edge!).
                PaperSize chosenPaper = FindBestDriverPaperSize(pd.PrinterSettings, widthHundredths, heightHundredths, opts.IsContinuousRoll);
                if (chosenPaper != null)
                {
                    pd.DefaultPageSettings.PaperSize = chosenPaper;
                }
                else
                {
                    pd.DefaultPageSettings.PaperSize = new PaperSize("HadoPrintCustom", widthHundredths, heightHundredths);
                }
                bool isLandscape = string.Equals(opts.OrientationMode, "landscape", StringComparison.OrdinalIgnoreCase) || opts.Landscape;
                pd.DefaultPageSettings.Landscape = isLandscape;
                pd.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
                pd.OriginAtMargins = false;

                pd.QueryPageSettings += delegate(object s, QueryPageSettingsEventArgs qe)
                {
                    if (chosenPaper != null)
                    {
                        qe.PageSettings.PaperSize = chosenPaper;
                    }
                };

                pd.PrintPage += delegate(object sender, PrintPageEventArgs e)
                {
                    if (token.IsCancellationRequested)
                    {
                        e.Cancel = true;
                        e.HasMorePages = false;
                        return;
                    }

                    Bitmap bmp = sequence[pageIndex];
                    Graphics g = e.Graphics;
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.SmoothingMode = SmoothingMode.None;
                    g.PixelOffsetMode = PixelOffsetMode.Default;

                    // On thermal drivers, PrintableArea already excludes hardware margins,
                    // and XP-80C's head is strictly 72.1mm (283 hundredths) for 80mm / 48mm (189) for 58mm.
                    RectangleF area = e.PageSettings.PrintableArea;
                    if (area.Width < 20 || area.Height < 20) area = e.Graphics.VisibleClipBounds;
                    if (area.Width < 20 || area.Height < 20)
                        area = new RectangleF(0, 0, Math.Max(100, e.PageBounds.Width), Math.Max(100, e.PageBounds.Height));

                    float maxHardwareW = area.Width;
                    if (opts.PaperWidthMm <= 62) maxHardwareW = Math.Min(maxHardwareW, MmToHundredthsInch(48.0));
                    else if (opts.PaperWidthMm >= 68 && opts.PaperWidthMm <= 86) maxHardwareW = Math.Min(maxHardwareW, MmToHundredthsInch(71.5));

                    float targetW = Math.Min(maxHardwareW, widthHundredths);
                    float margin = MmToHundredthsInch(Math.Max(0, opts.MarginMm));
                    float usableW = Math.Max(20, targetW - margin * 2);
                    float usableH = Math.Max(20, area.Height - margin * 2);

                    // Compute target height capped by label aspect ratio so continuous/210mm drivers don't push content off-top
                    if (opts.IsContinuousRoll || opts.PaperHeightMm <= 10)
                    {
                        float maxByRatio = (usableW * ((float)bmp.Height / Math.Max(1, bmp.Width))) + margin * 2;
                        usableH = Math.Min(usableH, Math.Max(usableW * 0.4f, maxByRatio));
                    }
                    else
                    {
                        usableH = Math.Min(usableH, Math.Max(20, MmToHundredthsInch(opts.PaperHeightMm) - margin * 2));
                    }

                    string scaleMode = (opts.ScaleMode ?? (opts.FitToPage ? "fit" : "none")).ToLowerInvariant();
                    float dpiRef = opts.Dpi >= 150 ? opts.Dpi : 203f;
                    float actualW = (bmp.Width / dpiRef) * 100f;

                    float scale;
                    if (scaleMode == "custom")
                    {
                        float pct = opts.CustomScalePercent > 0 ? opts.CustomScalePercent : 100f;
                        scale = (pct / 100f) * Math.Min(usableW / Math.Max(1, bmp.Width), usableH / Math.Max(1, bmp.Height));
                    }
                    else if (scaleMode == "none")
                    {
                        scale = (actualW / Math.Max(1, bmp.Width));
                    }
                    else if (scaleMode == "reduce")
                    {
                        float fitScale = Math.Min(usableW / Math.Max(1, bmp.Width), usableH / Math.Max(1, bmp.Height));
                        float nativeScale = (actualW / Math.Max(1, bmp.Width));
                        scale = Math.Min(fitScale, nativeScale);
                    }
                    else
                    {
                        // For continuous / auto-length thermal prints, always fill usableW so short tickets don't shrink & shift right
                        if (opts.IsContinuousRoll || opts.PaperHeightMm <= 10)
                            scale = usableW / Math.Max(1, bmp.Width);
                        else
                            scale = Math.Min(usableW / Math.Max(1, bmp.Width), usableH / Math.Max(1, bmp.Height));
                    }

                    float dw = Math.Min(maxHardwareW, bmp.Width * scale);
                    float dh = bmp.Height * (dw / Math.Max(1, bmp.Width));
                    float dx = margin;
                    float dy = margin;

                    if (opts.AutoCenter && dw < usableW * 0.96f)
                    {
                        dx = margin + Math.Max(0, (usableW - dw) / 2f);
                    }

                    // Ensure we NEVER draw past maxHardwareW (stops right-to-left circular wraparound on XP-80C!)
                    if (dx + dw > maxHardwareW)
                    {
                        dw = Math.Max(10, maxHardwareW - dx);
                    }

                    // Draw using standard 1/100 inch Display units — matching PrintableArea coordinates
                    RectangleF srcRect = new RectangleF(0, 0, bmp.Width, bmp.Height);
                    RectangleF dstRect = new RectangleF(dx, dy, dw, dh);
                    g.DrawImage(bmp, dstRect, srcRect, GraphicsUnit.Pixel);

                    pageIndex++;
                    e.HasMorePages = (pageIndex < sequence.Count);
                };

                pd.Print();
            }
        }

        private static PaperSize FindBestDriverPaperSize(PrinterSettings ps, int targetW, int targetH, bool isRoll)
        {
            try
            {
                if (ps == null || ps.PaperSizes == null || ps.PaperSizes.Count == 0) return null;
                PaperSize best = null;
                int bestScore = int.MaxValue;
                foreach (PaperSize p in ps.PaperSizes)
                {
                    if (p.Width <= 0 || p.Height <= 0) continue;
                    int dw = Math.Abs(p.Width - targetW);
                    // Prefer sizes whose width fits the requested paper closely, and height >= targetH
                    int dh = isRoll ? (p.Height >= targetH ? p.Height : (targetH - p.Height) * 5) : Math.Abs(p.Height - targetH);
                    int score = dw * 4 + dh;
                    if (p.Width <= targetW + 25 && score < bestScore)
                    {
                        bestScore = score;
                        best = p;
                    }
                }
                if (best != null) return best;
                return ps.DefaultPageSettings != null ? ps.DefaultPageSettings.PaperSize : null;
            }
            catch
            {
                return null;
            }
        }

        private static int MmToHundredthsInch(double mm)
        {
            return Math.Max(50, (int)Math.Round(mm / 25.4 * 100.0));
        }

        private static PrintJobDto CloneJobForClient(PrintJobDto src)
        {
            PrintJobDto dto = new PrintJobDto();
            dto.Id = src.Id;
            dto.SpoolerJobId = src.SpoolerJobId;
            dto.Source = src.Source;
            dto.ClientName = src.ClientName;
            dto.PrinterName = src.PrinterName;
            dto.DocumentName = src.DocumentName;
            dto.JobType = src.JobType;
            dto.FileExt = src.FileExt;
            dto.StoredFilePath = ""; // Do not leak server paths over LAN API
            dto.RawTextContent = "";
            dto.Options = CloneOptions(src.Options);
            dto.Pages = src.Pages;
            dto.Copies = src.Copies;
            dto.Status = src.Status;
            dto.StatusMessage = src.StatusMessage;
            dto.CreatedAt = src.CreatedAt;
            dto.CompletedAt = src.CompletedAt;
            dto.FileSizeBytes = src.FileSizeBytes;
            dto.IsSpoolerOnly = src.IsSpoolerOnly;
            dto.CanCancel = src.CanCancel;
            dto.CanReprint = src.CanReprint;
            return dto;
        }

        private static PrintOptions CloneOptions(PrintOptions src)
        {
            if (src == null) return new PrintOptions();
            PrintOptions o = new PrintOptions();
            o.PrinterName = src.PrinterName;
            o.PaperWidthMm = src.PaperWidthMm;
            o.PaperHeightMm = src.PaperHeightMm;
            o.IsContinuousRoll = src.IsContinuousRoll;
            o.Copies = src.Copies;
            o.Landscape = src.Landscape;
            o.RotateDegrees = src.RotateDegrees;
            o.FitToPage = src.FitToPage;
            o.MarginMm = src.MarginMm;
            o.Dpi = src.Dpi;
            o.ConvertToMono = src.ConvertToMono;
            o.UseDithering = src.UseDithering;
            o.Threshold = src.Threshold;
            o.PageFrom = src.PageFrom;
            o.PageTo = src.PageTo;
            o.PageRangeSpec = src.PageRangeSpec;
            o.PageSubset = src.PageSubset;
            o.ReversePages = src.ReversePages;
            o.Collate = src.Collate;
            o.ScaleMode = src.ScaleMode;
            o.CustomScalePercent = src.CustomScalePercent;
            o.AutoCenter = src.AutoCenter;
            o.AutoRotate = src.AutoRotate;
            o.OrientationMode = src.OrientationMode;
            o.ChoosePaperByPdfSize = src.ChoosePaperByPdfSize;
            o.Grayscale = src.Grayscale;
            o.AutoCut = src.AutoCut;
            o.UseEscPosRaster = src.UseEscPosRaster;
            o.FeedLinesAfterPrint = src.FeedLinesAfterPrint;
            o.TextFontSize = src.TextFontSize;
            o.TextBold = src.TextBold;
            o.TextAlign = src.TextAlign;
            o.HeaderText = src.HeaderText;
            o.FooterText = src.FooterText;
            return o;
        }

        private void NotifyChanged()
        {
            Action ev = StateChanged;
            if (ev != null)
            {
                try { ev(); } catch { }
            }
        }
    }
}
