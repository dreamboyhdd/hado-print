using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace HadoPrint
{
    public class UpdateCheckResult
    {
        public bool Success { get; set; }
        public bool UpdateAvailable { get; set; }
        public string CurrentVersion { get; set; }
        public string LatestVersion { get; set; }
        public string TagName { get; set; }
        public string ReleaseUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public string AssetName { get; set; }
        public string DownloadUrl { get; set; }
        public long AssetSize { get; set; }
        public string ExpectedSha256 { get; set; }
        public string ErrorMessage { get; set; }
    }

    public static class AutoUpdater
    {
        public const string DefaultRepo = "dreamboyhdd/hado-print";
        public const string ExeAssetName = "HadoPrint.exe";

        public static string GetCurrentVersion()
        {
            try
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                if (v != null)
                {
                    return string.Format("{0}.{1}.{2}", v.Major, v.Minor, Math.Max(0, v.Build));
                }
            }
            catch { }
            return AppMeta.AppVersion;
        }

        public static string GetStagedUpdatePath()
        {
            return Application.ExecutablePath + ".new";
        }

        public static void EnableTls12()
        {
            try
            {
                // TLS 1.2 (3072) | TLS 1.1 (768) | TLS 1.0 (192)
                ServicePointManager.SecurityProtocol =
                    (SecurityProtocolType)3072 |
                    (SecurityProtocolType)768 |
                    SecurityProtocolType.Tls;
            }
            catch { }
        }

        public static void CleanupTempArtifacts()
        {
            try
            {
                string oldPath = Application.ExecutablePath + ".old";
                if (File.Exists(oldPath)) File.Delete(oldPath);
            }
            catch { }
        }

        public static bool HasStagedUpdate()
        {
            string staged = GetStagedUpdatePath();
            if (!File.Exists(staged)) return false;
            return IsValidPeExecutable(staged);
        }

        public static Version ParseVersion(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return new Version(0, 0, 0);
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int dash = s.IndexOf('-');
            if (dash > 0) s = s.Substring(0, dash);
            int plus = s.IndexOf('+');
            if (plus > 0) s = s.Substring(0, plus);

            string[] parts = s.Split('.');
            int major = 0, minor = 0, build = 0, rev = 0;
            if (parts.Length >= 1) int.TryParse(parts[0], out major);
            if (parts.Length >= 2) int.TryParse(parts[1], out minor);
            if (parts.Length >= 3) int.TryParse(parts[2], out build);
            if (parts.Length >= 4) int.TryParse(parts[3], out rev);
            return new Version(Math.Max(0, major), Math.Max(0, minor), Math.Max(0, build), Math.Max(0, rev));
        }

        public static UpdateCheckResult CheckForUpdate(string repo)
        {
            if (string.IsNullOrEmpty(repo)) repo = DefaultRepo;
            UpdateCheckResult res = new UpdateCheckResult();
            res.CurrentVersion = GetCurrentVersion();
            res.ReleaseUrl = "https://github.com/" + repo + "/releases";

            EnableTls12();

            // Primary method: HTTP 302 redirect from /releases/latest (NEVER hits GitHub API 403 rate limits!)
            string redirectErr = "";
            if (TryCheckViaWebRedirect(repo, res, out redirectErr))
            {
                return res;
            }

            // Fallback method: GitHub REST API
            string apiUrl = "https://api.github.com/repos/" + repo.Trim('/') + "/releases/latest";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(apiUrl);
                req.Method = "GET";
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;
                req.UserAgent = "HadoPrint/" + res.CurrentVersion;
                req.Accept = "application/vnd.github+json";

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    Dictionary<string, object> dict = JsonHelper.Deserialize<Dictionary<string, object>>(json);
                    if (dict == null)
                    {
                        res.ErrorMessage = "Dữ liệu phản hồi từ GitHub không hợp lệ.";
                        return res;
                    }

                    string tag = GetStr(dict, "tag_name");
                    res.TagName = tag;
                    res.LatestVersion = tag.TrimStart('v', 'V');
                    res.ReleaseUrl = GetStr(dict, "html_url");
                    res.ReleaseNotes = GetStr(dict, "body");

                    if (dict.ContainsKey("assets") && dict["assets"] is System.Collections.ArrayList)
                    {
                        System.Collections.ArrayList assets = (System.Collections.ArrayList)dict["assets"];
                        Dictionary<string, object> bestAsset = null;
                        foreach (object item in assets)
                        {
                            Dictionary<string, object> a = item as Dictionary<string, object>;
                            if (a == null) continue;
                            string name = GetStr(a, "name");
                            if (string.Equals(name, ExeAssetName, StringComparison.OrdinalIgnoreCase))
                            {
                                bestAsset = a;
                                break;
                            }
                            if (bestAsset == null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            {
                                bestAsset = a;
                            }
                        }
                        if (bestAsset != null)
                        {
                            res.AssetName = GetStr(bestAsset, "name");
                            res.DownloadUrl = GetStr(bestAsset, "browser_download_url");
                            try { res.AssetSize = Convert.ToInt64(bestAsset["size"]); } catch { }
                            string digest = GetStr(bestAsset, "digest");
                            if (!string.IsNullOrEmpty(digest) && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                            {
                                res.ExpectedSha256 = digest.Substring(7).Trim().ToLowerInvariant();
                            }
                        }
                    }

                    Version curV = ParseVersion(res.CurrentVersion);
                    Version latV = ParseVersion(res.LatestVersion);
                    res.Success = true;
                    res.UpdateAvailable = (latV > curV) && !string.IsNullOrEmpty(res.DownloadUrl);
                    return res;
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse httpResp = wex.Response as HttpWebResponse;
                if (httpResp != null && httpResp.StatusCode == HttpStatusCode.NotFound)
                {
                    res.Success = true;
                    res.UpdateAvailable = false;
                    res.LatestVersion = res.CurrentVersion;
                    res.ErrorMessage = "Chưa có bản Release nào trên GitHub.";
                    return res;
                }
                res.ErrorMessage = "Không kiểm tra được cập nhật: " + (string.IsNullOrEmpty(redirectErr) ? wex.Message : redirectErr);
                return res;
            }
            catch (Exception ex)
            {
                res.ErrorMessage = "Lỗi kiểm tra cập nhật: " + (string.IsNullOrEmpty(redirectErr) ? ex.Message : redirectErr);
                return res;
            }
        }

        private static bool TryCheckViaWebRedirect(string repo, UpdateCheckResult res, out string error)
        {
            error = "";
            string url = "https://github.com/" + repo.Trim('/') + "/releases/latest";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.AllowAutoRedirect = false;
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;
                req.UserAgent = "HadoPrint/" + res.CurrentVersion;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    string location = resp.Headers["Location"] ?? "";
                    if (resp.StatusCode == HttpStatusCode.Found || resp.StatusCode == HttpStatusCode.MovedPermanently ||
                        resp.StatusCode == HttpStatusCode.RedirectKeepVerb || (int)resp.StatusCode == 307 || (int)resp.StatusCode == 308)
                    {
                        int idx = location.IndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase);
                        if (idx >= 0)
                        {
                            string tag = location.Substring(idx + "/releases/tag/".Length).Trim();
                            int q = tag.IndexOf('?');
                            if (q >= 0) tag = tag.Substring(0, q);
                            tag = Uri.UnescapeDataString(tag).Trim('/');
                            if (!string.IsNullOrEmpty(tag))
                            {
                                res.TagName = tag;
                                res.LatestVersion = tag.TrimStart('v', 'V');
                                res.ReleaseUrl = location.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                                    ? location
                                    : ("https://github.com" + location);
                                res.AssetName = ExeAssetName;
                                res.DownloadUrl = "https://github.com/" + repo.Trim('/') + "/releases/download/" + tag + "/" + ExeAssetName;
                                res.ExpectedSha256 = TryFetchExpectedSha256(repo, tag);

                                Version curV = ParseVersion(res.CurrentVersion);
                                Version latV = ParseVersion(res.LatestVersion);
                                res.Success = true;
                                res.UpdateAvailable = (latV > curV);
                                return true;
                            }
                        }
                        // Redirected back to /releases -> no release published yet
                        if (location.EndsWith("/releases", StringComparison.OrdinalIgnoreCase))
                        {
                            res.Success = true;
                            res.UpdateAvailable = false;
                            res.LatestVersion = res.CurrentVersion;
                            res.ErrorMessage = "Chưa có bản Release nào trên GitHub.";
                            return true;
                        }
                    }
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse httpResp = wex.Response as HttpWebResponse;
                if (httpResp != null)
                {
                    // .NET Framework throws WebException for 3xx sometimes on strict settings
                    string loc = httpResp.Headers["Location"] ?? "";
                    int idx = loc.IndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase);
                    if (idx >= 0)
                    {
                        string tag = loc.Substring(idx + "/releases/tag/".Length).Trim().Trim('/');
                        int q = tag.IndexOf('?');
                        if (q >= 0) tag = tag.Substring(0, q);
                        if (!string.IsNullOrEmpty(tag))
                        {
                            res.TagName = tag;
                            res.LatestVersion = tag.TrimStart('v', 'V');
                            res.ReleaseUrl = loc.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? loc : ("https://github.com" + loc);
                            res.AssetName = ExeAssetName;
                            res.DownloadUrl = "https://github.com/" + repo.Trim('/') + "/releases/download/" + tag + "/" + ExeAssetName;
                            res.ExpectedSha256 = TryFetchExpectedSha256(repo, tag);
                            res.Success = true;
                            res.UpdateAvailable = (ParseVersion(res.LatestVersion) > ParseVersion(res.CurrentVersion));
                            return true;
                        }
                    }
                }
                error = wex.Message;
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return false;
        }

        private static string TryFetchExpectedSha256(string repo, string tag)
        {
            try
            {
                string sumUrl = "https://github.com/" + repo.Trim('/') + "/releases/download/" + tag + "/SHA256SUMS.txt";
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(sumUrl);
                req.Method = "GET";
                req.Timeout = 6000;
                req.ReadWriteTimeout = 6000;
                req.AllowAutoRedirect = true;
                req.UserAgent = "HadoPrint/" + GetCurrentVersion();
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.ASCII))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        line = line.Trim();
                        if (line.IndexOf(ExeAssetName, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length >= 1 && parts[0].Length == 64)
                            {
                                return parts[0].ToLowerInvariant();
                            }
                        }
                    }
                }
            }
            catch { }
            return "";
        }

        public static bool DownloadUpdate(UpdateCheckResult info, Action<int> progressPercent, out string error)
        {
            error = "";
            if (info == null || string.IsNullOrEmpty(info.DownloadUrl))
            {
                error = "Không có đường dẫn tải bản cập nhật.";
                return false;
            }

            EnableTls12();
            string staged = GetStagedUpdatePath();
            string tmp = staged + ".tmp";

            try
            {
                if (File.Exists(tmp)) File.Delete(tmp);

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(info.DownloadUrl);
                req.Method = "GET";
                req.Timeout = 30000;
                req.ReadWriteTimeout = 30000;
                req.AllowAutoRedirect = true;
                req.UserAgent = "HadoPrint/" + GetCurrentVersion();

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream net = resp.GetResponseStream())
                using (FileStream fs = File.Create(tmp))
                {
                    long total = resp.ContentLength > 0 ? resp.ContentLength : info.AssetSize;
                    byte[] buf = new byte[16384];
                    long received = 0;
                    int lastPct = -1;
                    int read;
                    while ((read = net.Read(buf, 0, buf.Length)) > 0)
                    {
                        fs.Write(buf, 0, read);
                        received += read;
                        if (total > 0 && progressPercent != null)
                        {
                            int pct = (int)Math.Min(100, (received * 100) / total);
                            if (pct != lastPct)
                            {
                                lastPct = pct;
                                try { progressPercent(pct); } catch { }
                            }
                        }
                    }
                }

                if (!IsValidPeExecutable(tmp))
                {
                    try { File.Delete(tmp); } catch { }
                    error = "Tệp cập nhật tải về không hợp lệ (không phải .exe Windows).";
                    return false;
                }

                if (!string.IsNullOrEmpty(info.ExpectedSha256))
                {
                    string actual = ComputeSha256(tmp);
                    if (!string.Equals(actual, info.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(tmp); } catch { }
                        error = "Mã kiểm tra SHA-256 không khớp! Đã hủy bản tải để đảm bảo an toàn.";
                        return false;
                    }
                }

                if (File.Exists(staged)) File.Delete(staged);
                File.Move(tmp, staged);
                if (progressPercent != null) { try { progressPercent(100); } catch { } }
                return true;
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                error = "Tải bản cập nhật thất bại: " + ex.Message;
                return false;
            }
        }

        public static bool ApplyStagedUpdateAndOptionallyRelaunch(bool relaunch, string extraArgs)
        {
            string staged = GetStagedUpdatePath();
            if (!HasStagedUpdate()) return false;

            string exePath = Application.ExecutablePath;
            string batPath = Path.Combine(Path.GetTempPath(), "hadoprint_update_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".bat");

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 > nul");
            sb.AppendLine("setlocal");
            sb.AppendLine("set \"TARGET=" + exePath + "\"");
            sb.AppendLine("set \"NEWFILE=" + staged + "\"");
            sb.AppendLine("set /a COUNT=0");
            sb.AppendLine(":retry");
            sb.AppendLine("timeout /t 1 /nobreak > nul");
            sb.AppendLine("if not exist \"%NEWFILE%\" goto done");
            sb.AppendLine("move /y \"%NEWFILE%\" \"%TARGET%\" > nul 2>&1");
            sb.AppendLine("if errorlevel 1 (");
            sb.AppendLine("  set /a COUNT+=1");
            sb.AppendLine("  if %COUNT% lss 20 goto retry");
            sb.AppendLine("  goto done");
            sb.AppendLine(")");
            if (relaunch)
            {
                string argsPart = string.IsNullOrEmpty(extraArgs) ? "" : (" " + extraArgs);
                sb.AppendLine("start \"\" \"%TARGET%\"" + argsPart);
            }
            sb.AppendLine(":done");
            sb.AppendLine("del \"%~f0\" > nul 2>&1");

            try
            {
                File.WriteAllText(batPath, sb.ToString(), new UTF8Encoding(false));
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = "/c \"" + batPath + "\"";
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsValidPeExecutable(string path)
        {
            try
            {
                FileInfo fi = new FileInfo(path);
                if (!fi.Exists || fi.Length < 30 * 1024) return false;
                using (FileStream fs = File.OpenRead(path))
                {
                    int b0 = fs.ReadByte();
                    int b1 = fs.ReadByte();
                    return (b0 == 'M' && b1 == 'Z');
                }
            }
            catch
            {
                return false;
            }
        }

        public static string ComputeSha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static string GetStr(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return "";
            return Convert.ToString(dict[key]);
        }
    }
}
