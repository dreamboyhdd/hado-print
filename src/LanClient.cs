using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace HadoPrint
{
    public class LanClient
    {
        private readonly AppConfig _config;

        public LanClient(AppConfig config)
        {
            _config = config;
        }

        private string BaseUrl()
        {
            string host = (_config.ServerHost ?? "127.0.0.1").Trim();
            if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) host = host.Substring(7);
            if (host.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) host = host.Substring(8);
            int slash = host.IndexOf('/');
            if (slash >= 0) host = host.Substring(0, slash);
            if (host.Contains(":"))
            {
                return "http://" + host;
            }
            return "http://" + host + ":" + _config.HttpPort;
        }

        private T SendRequest<T>(string method, string path, object bodyObj, int timeoutMs, out string message)
        {
            message = "";
            string url = BaseUrl() + path;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.ContentType = "application/json; charset=utf-8";
            req.AllowAutoRedirect = false;
            req.Proxy = null;
            req.ServicePoint.Expect100Continue = false;

            if (!string.IsNullOrEmpty(_config.AuthPin))
            {
                req.Headers["X-HadoPrint-Pin"] = _config.AuthPin;
            }

            if (method == "POST")
            {
                string json = bodyObj != null ? JsonHelper.Serialize(bodyObj) : "{}";
                byte[] data = Encoding.UTF8.GetBytes(json);
                req.ContentLength = data.Length;
                using (Stream reqStream = req.GetRequestStream())
                {
                    reqStream.Write(data, 0, data.Length);
                }
            }

            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string text = sr.ReadToEnd();
                    ApiResponse<T> api = JsonHelper.Deserialize<ApiResponse<T>>(text);
                    if (api == null) throw new Exception("Phản hồi từ máy chủ không hợp lệ.");
                    message = api.Message ?? "";
                    if (!api.Ok) throw new Exception(string.IsNullOrEmpty(message) ? "Máy chủ trả về lỗi." : message);
                    return api.Data;
                }
            }
            catch (WebException wex)
            {
                if (wex.Response != null)
                {
                    try
                    {
                        using (StreamReader sr = new StreamReader(wex.Response.GetResponseStream(), Encoding.UTF8))
                        {
                            string errBody = sr.ReadToEnd();
                            ApiResponse<object> api = JsonHelper.Deserialize<ApiResponse<object>>(errBody);
                            if (api != null && !string.IsNullOrEmpty(api.Message))
                            {
                                throw new Exception(api.Message);
                            }
                        }
                    }
                    catch (Exception inner)
                    {
                        if (inner != wex && !string.IsNullOrEmpty(inner.Message)) throw inner;
                    }
                }
                throw new Exception("Không kết nối được Laptop (" + BaseUrl() + "): " + wex.Message);
            }
        }

        public ServerStatusDto GetStatus()
        {
            string msg;
            return SendRequest<ServerStatusDto>("GET", "/api/status", null, 4000, out msg);
        }

        public List<PrintJobDto> GetQueue()
        {
            string msg;
            return SendRequest<List<PrintJobDto>>("GET", "/api/queue", null, 5000, out msg);
        }

        public List<PrintJobDto> GetHistory()
        {
            string msg;
            return SendRequest<List<PrintJobDto>>("GET", "/api/history", null, 6000, out msg);
        }

        public PrintJobDto PrintFile(string fileName, string fileExt, byte[] fileBytes, PrintOptions opts, out string message)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["FileName"] = fileName;
            payload["FileExt"] = fileExt;
            payload["FileBase64"] = Convert.ToBase64String(fileBytes);
            payload["ClientName"] = Environment.MachineName;
            payload["Options"] = opts;
            return SendRequest<PrintJobDto>("POST", "/api/print/file", payload, 45000, out message);
        }

        public PrintJobDto PrintText(string docName, string text, PrintOptions opts, out string message)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["DocumentName"] = docName;
            payload["Text"] = text;
            payload["ClientName"] = Environment.MachineName;
            payload["Options"] = opts;
            return SendRequest<PrintJobDto>("POST", "/api/print/text", payload, 15000, out message);
        }

        public bool CancelJob(string jobId, string printerName, int spoolerJobId, out string message)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["JobId"] = jobId;
            payload["PrinterName"] = printerName;
            payload["SpoolerJobId"] = spoolerJobId;
            SendRequest<object>("POST", "/api/job/cancel", payload, 8000, out message);
            return true;
        }

        public PrintJobDto ReprintJob(string jobId, out string message)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["JobId"] = jobId;
            return SendRequest<PrintJobDto>("POST", "/api/job/reprint", payload, 15000, out message);
        }

        public void ClearHistory(out string message)
        {
            SendRequest<object>("POST", "/api/history/clear", null, 8000, out message);
        }

        public ServerStatusDto SelectPrinter(string printerName, out string message)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["PrinterName"] = printerName;
            return SendRequest<ServerStatusDto>("POST", "/api/printer/select", payload, 8000, out message);
        }

        public void PausePrinter(string printerName, bool pause, out string message)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["PrinterName"] = printerName;
            payload["Pause"] = pause;
            SendRequest<object>("POST", "/api/printer/pause", payload, 8000, out message);
        }

        public void PurgePrinter(string printerName, out string message)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["PrinterName"] = printerName;
            SendRequest<object>("POST", "/api/printer/purge", payload, 8000, out message);
        }

        public PrintJobDto TestPrint(PrintOptions opts, out string message)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["Options"] = opts;
            return SendRequest<PrintJobDto>("POST", "/api/printer/test", payload, 15000, out message);
        }

        public PaperProfilesPayload GetPaperProfiles()
        {
            string msg;
            return SendRequest<PaperProfilesPayload>("GET", "/api/paper-profiles", null, 5000, out msg);
        }

        public PaperProfilesPayload SavePaperProfile(PaperProfileDto profile, bool setActive, bool applyToLaptopPrinter, out string message)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["Profile"] = profile;
            payload["SetActive"] = setActive;
            payload["ApplyToWindowsPrinter"] = applyToLaptopPrinter;
            return SendRequest<PaperProfilesPayload>("POST", "/api/paper-profiles/save", payload, 35000, out message);
        }

        public PaperProfilesPayload DeletePaperProfile(string name, out string message)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["Name"] = name;
            return SendRequest<PaperProfilesPayload>("POST", "/api/paper-profiles/delete", payload, 8000, out message);
        }

        public static List<DiscoveryResponseDto> DiscoverServers(int discoveryPort, int timeoutMs)
        {
            List<DiscoveryResponseDto> found = new List<DiscoveryResponseDto>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            UdpClient udp = null;
            try
            {
                udp = new UdpClient(0);
                udp.EnableBroadcast = true;
                udp.Client.ReceiveTimeout = 350;

                byte[] query = Encoding.UTF8.GetBytes(LanServer.DiscoveryMagic);
                IPEndPoint bcast = new IPEndPoint(IPAddress.Broadcast, discoveryPort);
                udp.Send(query, query.Length, bcast);

                // Also send subnet-directed broadcast for each local IPv4
                foreach (string ip in SystemSetup.GetLocalLanIps())
                {
                    string[] parts = ip.Split('.');
                    if (parts.Length == 4)
                    {
                        string sub = parts[0] + "." + parts[1] + "." + parts[2] + ".255";
                        try
                        {
                            udp.Send(query, query.Length, new IPEndPoint(IPAddress.Parse(sub), discoveryPort));
                        }
                        catch { }
                    }
                }

                DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (DateTime.UtcNow < deadline)
                {
                    try
                    {
                        IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                        byte[] resp = udp.Receive(ref remote);
                        string json = Encoding.UTF8.GetString(resp);
                        DiscoveryResponseDto dto = JsonHelper.Deserialize<DiscoveryResponseDto>(json);
                        if (dto != null && dto.Magic == LanServer.DiscoveryReplyMagic)
                        {
                            if (string.IsNullOrEmpty(dto.Ip)) dto.Ip = remote.Address.ToString();
                            string key = dto.Ip + ":" + dto.HttpPort;
                            if (!seen.Contains(key))
                            {
                                seen.Add(key);
                                found.Add(dto);
                            }
                        }
                    }
                    catch (SocketException)
                    {
                        // Timeout slice
                    }
                }
            }
            catch { }
            finally
            {
                if (udp != null) { try { udp.Close(); } catch { } }
            }
            return found;
        }
    }
}
