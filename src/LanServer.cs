using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace HadoPrint
{
    public class LanServer
    {
        public static string AppVersion { get { return AutoUpdater.GetCurrentVersion(); } }
        public const string DiscoveryMagic = "HADOPRINT_DISCOVER_V1";
        public const string DiscoveryReplyMagic = "HADOPRINT_SERVER_V1";
        private const int MaxBodyBytes = 60 * 1024 * 1024; // 60 MB

        private readonly AppConfig _config;
        private readonly PrintEngine _engine;
        private TcpListener _httpListener;
        private TcpListener _rawListener;
        private UdpClient _udpListener;
        private Thread _httpThread;
        private Thread _rawThread;
        private Thread _udpThread;
        private volatile bool _running;

        public bool HttpRunning { get; private set; }
        public bool RawRunning { get; private set; }
        public bool DiscoveryRunning { get; private set; }
        public string LastError { get; private set; }

        public event Action<string> LogMessage;
        public event Action ConfigChanged;

        public LanServer(AppConfig config, PrintEngine engine)
        {
            _config = config;
            _engine = engine;
            LastError = "";
        }

        public void Start()
        {
            Stop();
            _running = true;
            LastError = "";

            try
            {
                _httpListener = new TcpListener(IPAddress.Any, _config.HttpPort);
                _httpListener.Start(32);
                HttpRunning = true;
                _httpThread = new Thread(HttpAcceptLoop);
                _httpThread.IsBackground = true;
                _httpThread.Name = "HadoPrintHTTP";
                _httpThread.Start();
                Log("Đã mở cổng điều khiển LAN HTTP: " + _config.HttpPort);
            }
            catch (Exception ex)
            {
                HttpRunning = false;
                LastError = "Không mở được cổng HTTP " + _config.HttpPort + ": " + ex.Message;
                Log(LastError);
            }

            if (_config.EnableRawTcpServer)
            {
                try
                {
                    _rawListener = new TcpListener(IPAddress.Any, _config.RawTcpPort);
                    _rawListener.Start(16);
                    RawRunning = true;
                    _rawThread = new Thread(RawAcceptLoop);
                    _rawThread.IsBackground = true;
                    _rawThread.Name = "HadoPrintRAW9100";
                    _rawThread.Start();
                    Log("Đã mở cổng in RAW TCP (ESC/POS, Ctrl+P): " + _config.RawTcpPort);
                }
                catch (Exception ex)
                {
                    RawRunning = false;
                    Log("Không mở được cổng RAW " + _config.RawTcpPort + ": " + ex.Message);
                }
            }

            try
            {
                _udpListener = new UdpClient();
                _udpListener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _udpListener.Client.Bind(new IPEndPoint(IPAddress.Any, _config.DiscoveryPort));
                DiscoveryRunning = true;
                _udpThread = new Thread(UdpDiscoveryLoop);
                _udpThread.IsBackground = true;
                _udpThread.Name = "HadoPrintUDP";
                _udpThread.Start();
            }
            catch (Exception ex)
            {
                DiscoveryRunning = false;
                Log("Tự động tìm kiếm LAN (UDP " + _config.DiscoveryPort + ") không bật được: " + ex.Message);
            }
        }

        public void Stop()
        {
            _running = false;
            HttpRunning = false;
            RawRunning = false;
            DiscoveryRunning = false;

            try { if (_httpListener != null) _httpListener.Stop(); } catch { }
            try { if (_rawListener != null) _rawListener.Stop(); } catch { }
            try { if (_udpListener != null) _udpListener.Close(); } catch { }

            _httpListener = null;
            _rawListener = null;
            _udpListener = null;
        }

        private void HttpAcceptLoop()
        {
            while (_running)
            {
                try
                {
                    TcpClient client = _httpListener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleHttpClient, client);
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void HandleHttpClient(object state)
        {
            TcpClient client = (TcpClient)state;
            try
            {
                client.ReceiveTimeout = 60000;
                client.SendTimeout = 60000;
                using (NetworkStream stream = client.GetStream())
                {
                    string remoteIp = "";
                    try
                    {
                        IPEndPoint ep = client.Client.RemoteEndPoint as IPEndPoint;
                        if (ep != null) remoteIp = ep.Address.ToString();
                    }
                    catch { }

                    HttpRequestData req = ReadHttpRequest(stream);
                    if (req == null) return;

                    if (req.Method == "OPTIONS")
                    {
                        WriteHttpResponse(stream, 204, "No Content", "text/plain; charset=utf-8", new byte[0]);
                        return;
                    }

                    string path = req.Path;
                    int qIdx = path.IndexOf('?');
                    if (qIdx >= 0) path = path.Substring(0, qIdx);

                    if (path == "/" || path == "/health")
                    {
                        string ip = SystemSetup.GetPrimaryLanIp();
                        string html = "<!doctype html><html lang='vi'><meta charset='utf-8'><title>Hado Print Server</title>" +
                            "<body style='font-family:Segoe UI,sans-serif;background:#f8fafc;color:#0f172a;padding:32px'>" +
                            "<div style='max-width:560px;margin:auto;background:#fff;padding:24px;border-radius:12px;border:1px solid #e2e8f0'>" +
                            "<h2 style='margin-top:0;color:#2563eb'>Hado Print Máy chủ đang hoạt động</h2>" +
                            "<p>Máy tính: <b>" + WebUtility.HtmlEncode(Environment.MachineName) + "</b></p>" +
                            "<p>Địa chỉ IP LAN: <b>" + WebUtility.HtmlEncode(ip) + "</b></p>" +
                            "<p>Cổng điều khiển Exe: <b>" + _config.HttpPort + "</b> | Cổng RAW TCP: <b>" + _config.RawTcpPort + "</b></p>" +
                            "<p>Máy in đang chọn: <b>" + WebUtility.HtmlEncode(_config.SelectedPrinter) + "</b></p>" +
                            "<p style='color:#475569;font-size:13px'>Hãy mở <b>HadoPrint.exe</b> trên PC (chế độ Máy trạm), nhập IP <b>" + WebUtility.HtmlEncode(ip) + "</b> hoặc bấm <b>Tìm Laptop tự động</b> để điều khiển và in.</p>" +
                            "</div></body></html>";
                        WriteHttpResponse(stream, 200, "OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html));
                        return;
                    }

                    // Check PIN auth if configured
                    if (!string.IsNullOrEmpty(_config.AuthPin))
                    {
                        string pinHeader = "";
                        req.Headers.TryGetValue("x-hadoprint-pin", out pinHeader);
                        if (!string.Equals(pinHeader ?? "", _config.AuthPin, StringComparison.Ordinal))
                        {
                            WriteJsonError(stream, 401, "Unauthorized", "Sai mã PIN truy cập máy chủ in. Vui lòng kiểm tra mã PIN ở cài đặt.");
                            return;
                        }
                    }

                    RouteApi(stream, req.Method, path, req.BodyText, remoteIp);
                }
            }
            catch (Exception ex)
            {
                Log("Lỗi xử lý kết nối HTTP: " + ex.Message);
            }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private void RouteApi(NetworkStream stream, string method, string path, string body, string remoteIp)
        {
            try
            {
                if (method == "GET" && path == "/api/status")
                {
                    ServerStatusDto st = BuildStatusDto();
                    WriteJsonOk(stream, st, "OK");
                    return;
                }

                if (method == "GET" && path == "/api/printers")
                {
                    WriteJsonOk(stream, WinSpoolHelper.ListPrinters(), "OK");
                    return;
                }

                if (method == "GET" && path == "/api/queue")
                {
                    WriteJsonOk(stream, _engine.GetQueue(_config.SelectedPrinter), "OK");
                    return;
                }

                if (method == "GET" && path == "/api/history")
                {
                    WriteJsonOk(stream, _engine.GetHistory(), "OK");
                    return;
                }

                if (method == "POST" && path == "/api/print/file")
                {
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(body);
                    string fileName = GetString(dict, "FileName");
                    string fileExt = GetString(dict, "FileExt");
                    string b64 = GetString(dict, "FileBase64");
                    string clientName = GetString(dict, "ClientName");
                    if (string.IsNullOrEmpty(clientName)) clientName = remoteIp;

                    if (string.IsNullOrEmpty(b64))
                    {
                        WriteJsonError(stream, 400, "Bad Request", "Thiếu dữ liệu tệp in.");
                        return;
                    }

                    byte[] fileBytes = Convert.FromBase64String(b64);
                    PrintOptions opts = ExtractOptions(dict);
                    PrintJobDto job = _engine.EnqueueFileJob(fileName, fileExt, fileBytes, opts, "PC Remote", clientName);
                    Log("Nhận lệnh in file '" + job.DocumentName + "' từ " + clientName);
                    WriteJsonOk(stream, job, "Đã thêm vào hàng đợi in trên Laptop.");
                    return;
                }

                if (method == "POST" && path == "/api/print/text")
                {
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(body);
                    string docName = GetString(dict, "DocumentName");
                    string text = GetString(dict, "Text");
                    string clientName = GetString(dict, "ClientName");
                    if (string.IsNullOrEmpty(clientName)) clientName = remoteIp;

                    PrintOptions opts = ExtractOptions(dict);
                    PrintJobDto job = _engine.EnqueueTextJob(docName, text, opts, "PC Remote", clientName);
                    Log("Nhận lệnh in văn bản '" + job.DocumentName + "' từ " + clientName);
                    WriteJsonOk(stream, job, "Đã thêm lệnh in văn bản vào hàng đợi.");
                    return;
                }

                if (method == "POST" && path == "/api/job/cancel")
                {
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(body);
                    string jobId = GetString(dict, "JobId");
                    string printerName = GetString(dict, "PrinterName");
                    int spoolId = GetInt(dict, "SpoolerJobId");
                    string msg;
                    bool ok = _engine.CancelJob(jobId, printerName, spoolId, out msg);
                    Log("Hủy lệnh in (" + jobId + "): " + msg);
                    if (ok) WriteJsonOk<object>(stream, null, msg);
                    else WriteJsonError(stream, 400, "Bad Request", msg);
                    return;
                }

                if (method == "POST" && path == "/api/job/reprint")
                {
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(body);
                    string jobId = GetString(dict, "JobId");
                    string msg;
                    PrintJobDto job = _engine.ReprintJob(jobId, out msg);
                    if (job != null) WriteJsonOk(stream, job, msg);
                    else WriteJsonError(stream, 400, "Bad Request", msg);
                    return;
                }

                if (method == "POST" && path == "/api/history/clear")
                {
                    _engine.ClearHistory();
                    Log("Đã xóa lịch sử in theo yêu cầu từ " + remoteIp);
                    WriteJsonOk<object>(stream, null, "Đã xóa lịch sử in.");
                    return;
                }

                if (method == "POST" && path == "/api/printer/select")
                {
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(body);
                    string name = GetString(dict, "PrinterName");
                    if (string.IsNullOrEmpty(name))
                    {
                        WriteJsonError(stream, 400, "Bad Request", "Thiếu tên máy in.");
                        return;
                    }
                    _config.SelectedPrinter = name;
                    Log("Đổi máy in mặc định trên Laptop sang: " + name);
                    WriteJsonOk(stream, BuildStatusDto(), "Đã chuyển sang máy in: " + name);
                    return;
                }

                if (method == "POST" && path == "/api/printer/pause")
                {
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(body);
                    bool pause = GetBool(dict, "Pause");
                    string printer = GetString(dict, "PrinterName");
                    if (string.IsNullOrEmpty(printer)) printer = _config.SelectedPrinter;
                    string err;
                    bool ok = WinSpoolHelper.PausePrinter(printer, pause, out err);
                    if (ok) WriteJsonOk<object>(stream, null, pause ? "Đã tạm dừng máy in." : "Đã tiếp tục máy in.");
                    else WriteJsonError(stream, 400, "Error", err);
                    return;
                }

                if (method == "POST" && path == "/api/printer/purge")
                {
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(body);
                    string printer = GetString(dict, "PrinterName");
                    if (string.IsNullOrEmpty(printer)) printer = _config.SelectedPrinter;
                    string err;
                    bool ok = WinSpoolHelper.PurgePrinter(printer, out err);
                    if (ok) WriteJsonOk<object>(stream, null, "Đã xóa toàn bộ hàng đợi máy in Windows.");
                    else WriteJsonError(stream, 400, "Error", err);
                    return;
                }

                if (method == "POST" && path == "/api/printer/test")
                {
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(body);
                    PrintOptions opts = ExtractOptions(dict);
                    if (opts.PaperWidthMm <= 15) opts.PaperWidthMm = 80;
                    opts.IsContinuousRoll = true;
                    opts.HeaderText = "HADO PRINT - IN THỬ";
                    opts.FooterText = "Kết nối LAN thành công!";
                    string sample = "Máy chủ: " + Environment.MachineName + "\r\n" +
                        "IP LAN: " + SystemSetup.GetPrimaryLanIp() + "\r\n" +
                        "Máy in: " + _config.SelectedPrinter + "\r\n" +
                        "Thời gian: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss") + "\r\n" +
                        "--------------------------------\r\n" +
                        "Tiếng Việt có dấu: ĂÂĐÊÔƠƯ áàảãạ\r\n" +
                        "Trạng thái: Sẵn sàng nhận lệnh in!";
                    PrintJobDto job = _engine.EnqueueTextJob("Phiếu in thử kết nối", sample, opts, "PC Remote", remoteIp);
                    WriteJsonOk(stream, job, "Đã gửi phiếu in thử tới máy in.");
                    return;
                }

                if (method == "GET" && path == "/api/paper-profiles")
                {
                    PaperProfilesPayload pl = new PaperProfilesPayload();
                    pl.Profiles = _config.PaperProfiles ?? new List<PaperProfileDto>();
                    pl.ActiveProfileName = _config.ActivePaperProfileName ?? "";
                    WriteJsonOk(stream, pl, "OK");
                    return;
                }

                if (method == "POST" && path == "/api/paper-profiles/save")
                {
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(body);
                    string profJson = (dict != null && dict.ContainsKey("Profile") && dict["Profile"] != null) ? JsonHelper.Serialize(dict["Profile"]) : "";
                    PaperProfileDto prof = JsonHelper.Deserialize<PaperProfileDto>(profJson);
                    bool setActive = GetBool(dict, "SetActive");
                    bool applyWindows = GetBool(dict, "ApplyToWindowsPrinter");

                    if (prof == null || string.IsNullOrEmpty((prof.Name ?? "").Trim()))
                    {
                        WriteJsonError(stream, 400, "Bad Request", "Thiếu tên khổ in.");
                        return;
                    }
                    prof.Name = prof.Name.Trim();
                    if (prof.WidthMm < 20 || prof.WidthMm > 350)
                    {
                        WriteJsonError(stream, 400, "Bad Request", "Chiều rộng khổ in phải từ 20 đến 350 mm.");
                        return;
                    }
                    if (!prof.IsContinuousRoll && (prof.HeightMm < 15 || prof.HeightMm > 600))
                    {
                        WriteJsonError(stream, 400, "Bad Request", "Chiều dài khổ in phải từ 15 đến 600 mm (hoặc chọn giấy cuộn).");
                        return;
                    }
                    prof.UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    if (string.IsNullOrEmpty(prof.SavedBy)) prof.SavedBy = remoteIp;

                    if (_config.PaperProfiles == null) _config.PaperProfiles = new List<PaperProfileDto>();
                    int foundIdx = -1;
                    for (int i = 0; i < _config.PaperProfiles.Count; i++)
                    {
                        if (string.Equals(_config.PaperProfiles[i].Name, prof.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            foundIdx = i;
                            break;
                        }
                    }
                    if (foundIdx >= 0) _config.PaperProfiles[foundIdx] = prof;
                    else _config.PaperProfiles.Add(prof);

                    if (setActive)
                    {
                        _config.ActivePaperProfileName = prof.Name;
                        _config.LastPaperPresetId = "custom";
                        _config.CustomWidthMm = prof.WidthMm;
                        _config.CustomHeightMm = prof.IsContinuousRoll ? 0 : prof.HeightMm;
                    }

                    Action cfgEv = ConfigChanged;
                    if (cfgEv != null) { try { cfgEv(); } catch { } }

                    string msg = "Đã lưu khổ in '" + prof.Name + "' trên Máy chủ (Laptop).";
                    if (applyWindows && !string.IsNullOrEmpty(_config.SelectedPrinter) && !prof.IsContinuousRoll)
                    {
                        string winMsg;
                        SystemSetup.SyncPcPrinterPaperSize(_config.SelectedPrinter, prof.Name, prof.WidthMm, prof.HeightMm, out winMsg);
                        msg += " " + winMsg;
                    }

                    Log("Đồng bộ khổ in '" + prof.Name + "' (" + prof.WidthMm + "×" + (prof.IsContinuousRoll ? "cuộn" : prof.HeightMm.ToString()) + " mm) từ " + remoteIp);

                    PaperProfilesPayload pl = new PaperProfilesPayload();
                    pl.Profiles = _config.PaperProfiles;
                    pl.ActiveProfileName = _config.ActivePaperProfileName;
                    WriteJsonOk(stream, pl, msg);
                    return;
                }

                if (method == "POST" && path == "/api/paper-profiles/delete")
                {
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(body);
                    string name = GetString(dict, "Name");
                    if (_config.PaperProfiles != null && !string.IsNullOrEmpty(name))
                    {
                        for (int i = _config.PaperProfiles.Count - 1; i >= 0; i--)
                        {
                            if (string.Equals(_config.PaperProfiles[i].Name, name, StringComparison.OrdinalIgnoreCase))
                                _config.PaperProfiles.RemoveAt(i);
                        }
                        if (string.Equals(_config.ActivePaperProfileName, name, StringComparison.OrdinalIgnoreCase))
                            _config.ActivePaperProfileName = _config.PaperProfiles.Count > 0 ? _config.PaperProfiles[0].Name : "";
                        Action cfgEv = ConfigChanged;
                        if (cfgEv != null) { try { cfgEv(); } catch { } }
                    }
                    PaperProfilesPayload pl = new PaperProfilesPayload();
                    pl.Profiles = _config.PaperProfiles ?? new List<PaperProfileDto>();
                    pl.ActiveProfileName = _config.ActivePaperProfileName ?? "";
                    WriteJsonOk(stream, pl, "Đã xóa khổ in '" + name + "' trên Máy chủ.");
                    return;
                }

                WriteJsonError(stream, 404, "Not Found", "Không tìm thấy đường dẫn API: " + path);
            }
            catch (Exception ex)
            {
                WriteJsonError(stream, 500, "Internal Server Error", ex.Message);
            }
        }

        private ServerStatusDto BuildStatusDto()
        {
            ServerStatusDto st = new ServerStatusDto();
            st.AppVersion = AppVersion;
            st.HostName = Environment.MachineName;
            st.AllIps = SystemSetup.GetLocalLanIps();
            st.LocalIp = SystemSetup.GetPrimaryLanIp();
            st.HttpPort = _config.HttpPort;
            st.RawTcpPort = _config.RawTcpPort;
            st.RawTcpRunning = RawRunning;
            st.AuthRequired = !string.IsNullOrEmpty(_config.AuthPin);
            st.Printers = WinSpoolHelper.ListPrinters();
            st.SelectedPrinter = _config.SelectedPrinter;
            if (string.IsNullOrEmpty(st.SelectedPrinter) && st.Printers.Count > 0)
            {
                st.SelectedPrinter = st.Printers[0].Name;
            }
            st.SelectedPrinterInfo = WinSpoolHelper.GetPrinterInfo(st.SelectedPrinter);
            st.QueueCount = _engine.GetQueueCount();
            st.HistoryCount = _engine.GetHistoryCount();
            st.ServerTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            st.PaperProfiles = _config.PaperProfiles ?? new List<PaperProfileDto>();
            st.ActivePaperProfileName = _config.ActivePaperProfileName ?? "";
            return st;
        }

        private void RawAcceptLoop()
        {
            while (_running)
            {
                try
                {
                    TcpClient client = _rawListener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleRawClient, client);
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void HandleRawClient(object state)
        {
            TcpClient client = (TcpClient)state;
            try
            {
                client.ReceiveTimeout = 10000;
                string remoteIp = "LAN";
                try
                {
                    IPEndPoint ep = client.Client.RemoteEndPoint as IPEndPoint;
                    if (ep != null) remoteIp = ep.Address.ToString();
                }
                catch { }

                using (NetworkStream ns = client.GetStream())
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[16384];
                    int total = 0;
                    while (true)
                    {
                        int read;
                        try { read = ns.Read(buf, 0, buf.Length); }
                        catch (IOException) { break; }
                        if (read <= 0) break;
                        total += read;
                        if (total > 20 * 1024 * 1024) break;
                        ms.Write(buf, 0, read);
                    }

                    byte[] data = ms.ToArray();
                    if (data.Length > 0)
                    {
                        RouteIncomingRawTcp(data, remoteIp);
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Lỗi cổng RAW TCP: " + ex.Message);
            }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private void RouteIncomingRawTcp(byte[] data, string remoteIp)
        {
            string ext = DetectBinaryPrintFormat(data);
            PrintOptions opts = new PrintOptions();
            opts.PrinterName = _config.SelectedPrinter;
            opts.PaperWidthMm = GetPresetWidthMm(_config.LastPaperPresetId, _config.CustomWidthMm);
            opts.PaperHeightMm = GetPresetHeightMm(_config.LastPaperPresetId, _config.CustomHeightMm);
            opts.IsContinuousRoll = (opts.PaperHeightMm <= 10);
            opts.FitToPage = _config.DefaultFitToPage;
            opts.MarginMm = _config.DefaultMarginMm;
            opts.Dpi = _config.DefaultDpi >= 150 ? _config.DefaultDpi : 203;
            opts.ConvertToMono = _config.DefaultConvertMono;
            opts.UseDithering = _config.DefaultDithering;
            opts.Threshold = _config.DefaultThreshold;
            opts.AutoCut = _config.AutoCutAfterPrint;
            opts.UseEscPosRaster = _config.UseEscPosRaster;
            opts.FeedLinesAfterPrint = _config.FeedLinesAfterPrint;

            if (ext == ".pdf" || ext == ".png" || ext == ".jpg" || ext == ".bmp")
            {
                string docName = "Lệnh in LAN " + ext.ToUpperInvariant() + " (" + data.Length + " B)";
                _engine.EnqueueFileJob(docName, ext, data, opts, "TCP 9100 / Ctrl+P", remoteIp);
                Log("Phát hiện " + ext.ToUpperInvariant() + " qua TCP " + _config.RawTcpPort + " từ " + remoteIp + " -> render chuẩn & tự cắt.");
                return;
            }

            if (ext == ".txt")
            {
                string text = "";
                try { text = Encoding.UTF8.GetString(data); }
                catch { text = Encoding.Default.GetString(data); }
                string cleaned = text.Trim('\0', '\f', '\r', '\n', ' ', '\t');
                if (cleaned.Length == 0)
                {
                    Log("Bỏ qua gói TCP " + _config.RawTcpPort + " rỗng/form-feed (" + data.Length + " B) từ " + remoteIp + " (tránh in giấy trắng).");
                    return;
                }
                string docName = "Văn bản Ctrl+P (" + data.Length + " B)";
                _engine.EnqueueTextJob(docName, text.TrimEnd('\0', '\f'), opts, "TCP 9100 / Ctrl+P", remoteIp);
                Log("Phát hiện text thuần (" + data.Length + " B) qua TCP " + _config.RawTcpPort + " từ " + remoteIp + " -> định dạng lại.");
                return;
            }

            // Binary driver / ESC/POS / TSPL / ZPL stream -> pass through verbatim (do NOT append extra cut,
            // because the Windows driver e.g. XP-80C already includes its own cut command!).
            string rawDoc = "Lệnh in RAW TCP " + _config.RawTcpPort + " (" + data.Length + " B)";
            _engine.EnqueueRawJob(rawDoc, data, _config.SelectedPrinter, "TCP 9100 / Ctrl+P", remoteIp, false);
            Log("Nhận " + data.Length + " bytes RAW/Driver qua TCP " + _config.RawTcpPort + " từ " + remoteIp);
        }

        public static string DetectBinaryPrintFormat(byte[] data)
        {
            if (data == null || data.Length == 0) return ".bin";

            // PDF
            if (data.Length >= 5 && data[0] == 0x25 && data[1] == 0x50 && data[2] == 0x44 && data[3] == 0x46 && data[4] == 0x2D)
                return ".pdf";
            // PNG
            if (data.Length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
                return ".png";
            // JPEG
            if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
                return ".jpg";
            // BMP
            if (data.Length >= 2 && data[0] == 0x42 && data[1] == 0x4D)
                return ".bmp";

            // Check if binary control codes exist (ESC/POS, GS, PCL, PostScript, TSPL, ZPL)
            int headLen = Math.Min(data.Length, 256);
            string headAscii = Encoding.ASCII.GetString(data, 0, headLen).ToUpperInvariant();
            if (headAscii.StartsWith("%!") || headAscii.Contains("^XA") || headAscii.Contains("SIZE ") ||
                headAscii.Contains("GAP ") || headAscii.Contains("CLS\r") || headAscii.Contains("CLS\n"))
                return ".bin";

            int sampleLen = Math.Min(data.Length, 512 * 1024);
            int controlCount = 0;
            for (int i = 0; i < sampleLen; i++)
            {
                byte b = data[i];
                if (b == 0x1B || b == 0x1D || b == 0x1C || b == 0x00)
                {
                    return ".bin";
                }
                if (b < 0x20 && b != 0x09 && b != 0x0A && b != 0x0D && b != 0x0C)
                {
                    controlCount++;
                }
            }
            if (controlCount == 0)
                return ".txt";

            return ".bin";
        }

        private static double GetPresetWidthMm(string presetId, double customW)
        {
            foreach (PaperPreset p in PaperPreset.GetDefaults())
            {
                if (p.Id == presetId && p.Id != "custom") return p.WidthMm;
            }
            return customW >= 20 ? customW : 80;
        }

        private static double GetPresetHeightMm(string presetId, double customH)
        {
            foreach (PaperPreset p in PaperPreset.GetDefaults())
            {
                if (p.Id == presetId && p.Id != "custom") return p.IsContinuousRoll ? 0 : p.HeightMm;
            }
            return customH;
        }

        private void UdpDiscoveryLoop()
        {
            IPEndPoint any = new IPEndPoint(IPAddress.Any, 0);
            while (_running)
            {
                try
                {
                    byte[] received = _udpListener.Receive(ref any);
                    string msg = Encoding.UTF8.GetString(received).Trim();
                    if (msg == DiscoveryMagic)
                    {
                        DiscoveryResponseDto resp = new DiscoveryResponseDto();
                        resp.Magic = DiscoveryReplyMagic;
                        resp.HostName = Environment.MachineName;
                        resp.Ip = SystemSetup.GetPrimaryLanIp();
                        resp.HttpPort = _config.HttpPort;
                        resp.RawTcpPort = _config.RawTcpPort;
                        resp.PrinterName = _config.SelectedPrinter;
                        PrinterInfoDto pi = WinSpoolHelper.GetPrinterInfo(_config.SelectedPrinter);
                        resp.PrinterStatus = pi != null ? pi.StatusText : "Không rõ";
                        resp.AuthRequired = !string.IsNullOrEmpty(_config.AuthPin);

                        byte[] outBytes = Encoding.UTF8.GetBytes(JsonHelper.Serialize(resp));
                        _udpListener.Send(outBytes, outBytes.Length, any);
                    }
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private class HttpRequestData
        {
            public string Method;
            public string Path;
            public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public string BodyText = "";
        }

        private static HttpRequestData ReadHttpRequest(NetworkStream stream)
        {
            MemoryStream headerBuf = new MemoryStream();
            byte[] one = new byte[1];
            int matchState = 0;
            while (headerBuf.Length < 65536)
            {
                int r = stream.Read(one, 0, 1);
                if (r <= 0) return null;
                byte b = one[0];
                headerBuf.WriteByte(b);
                if ((matchState == 0 && b == '\r') || (matchState == 2 && b == '\r')) matchState++;
                else if (matchState == 1 && b == '\n') matchState++;
                else if (matchState == 3 && b == '\n') { matchState = 4; break; }
                else matchState = (b == '\r') ? 1 : 0;
            }

            if (matchState != 4) return null;

            string headerText = Encoding.ASCII.GetString(headerBuf.ToArray());
            string[] lines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0) return null;

            string[] first = lines[0].Split(' ');
            if (first.Length < 2) return null;

            HttpRequestData req = new HttpRequestData();
            req.Method = first[0].Trim().ToUpperInvariant();
            req.Path = first[1].Trim();

            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrEmpty(lines[i])) break;
                int colon = lines[i].IndexOf(':');
                if (colon > 0)
                {
                    string key = lines[i].Substring(0, colon).Trim();
                    string val = lines[i].Substring(colon + 1).Trim();
                    req.Headers[key] = val;
                }
            }

            int contentLength = 0;
            string clStr;
            if (req.Headers.TryGetValue("Content-Length", out clStr))
            {
                int.TryParse(clStr, out contentLength);
            }

            if (contentLength > 0)
            {
                if (contentLength > MaxBodyBytes) throw new Exception("Dung lượng tệp vượt quá giới hạn 60MB.");
                byte[] body = new byte[contentLength];
                int offset = 0;
                while (offset < contentLength)
                {
                    int read = stream.Read(body, offset, contentLength - offset);
                    if (read <= 0) break;
                    offset += read;
                }
                req.BodyText = Encoding.UTF8.GetString(body, 0, offset);
            }

            return req;
        }

        private static void WriteJsonOk<T>(NetworkStream stream, T data, string message)
        {
            ApiResponse<T> resp = new ApiResponse<T>();
            resp.Ok = true;
            resp.Message = message;
            resp.Data = data;
            byte[] bytes = Encoding.UTF8.GetBytes(JsonHelper.Serialize(resp));
            WriteHttpResponse(stream, 200, "OK", "application/json; charset=utf-8", bytes);
        }

        private static void WriteJsonError(NetworkStream stream, int code, string statusText, string message)
        {
            ApiResponse<object> resp = new ApiResponse<object>();
            resp.Ok = false;
            resp.Message = message;
            resp.Data = null;
            byte[] bytes = Encoding.UTF8.GetBytes(JsonHelper.Serialize(resp));
            WriteHttpResponse(stream, code, statusText, "application/json; charset=utf-8", bytes);
        }

        private static void WriteHttpResponse(NetworkStream stream, int code, string statusText, string contentType, byte[] body)
        {
            if (body == null) body = new byte[0];
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat("HTTP/1.1 {0} {1}\r\n", code, statusText);
            sb.AppendFormat("Content-Type: {0}\r\n", contentType);
            sb.AppendFormat("Content-Length: {0}\r\n", body.Length);
            sb.Append("Access-Control-Allow-Origin: *\r\n");
            sb.Append("Access-Control-Allow-Headers: Content-Type, X-HadoPrint-Pin\r\n");
            sb.Append("Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n");
            sb.Append("Connection: close\r\n\r\n");

            byte[] headerBytes = Encoding.ASCII.GetBytes(sb.ToString());
            stream.Write(headerBytes, 0, headerBytes.Length);
            if (body.Length > 0)
            {
                stream.Write(body, 0, body.Length);
            }
            stream.Flush();
        }

        private static PrintOptions ExtractOptions(Dictionary<string, object> dict)
        {
            PrintOptions opts = new PrintOptions();
            if (dict == null || !dict.ContainsKey("Options") || dict["Options"] == null) return opts;
            try
            {
                string optJson = JsonHelper.Serialize(dict["Options"]);
                PrintOptions parsed = JsonHelper.Deserialize<PrintOptions>(optJson);
                if (parsed != null) return parsed;
            }
            catch { }
            return opts;
        }

        private static string GetString(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return "";
            return Convert.ToString(dict[key]);
        }

        private static int GetInt(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return 0;
            try { return Convert.ToInt32(dict[key]); } catch { return 0; }
        }

        private static bool GetBool(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return false;
            try { return Convert.ToBoolean(dict[key]); } catch { return false; }
        }

        private void Log(string msg)
        {
            Action<string> ev = LogMessage;
            if (ev != null)
            {
                try { ev(msg); } catch { }
            }
        }
    }
}
