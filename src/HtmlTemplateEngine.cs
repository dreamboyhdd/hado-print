using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace HadoPrint
{
    public class HtmlTemplateItem
    {
        public string FileName { get; set; }
        public string DisplayName { get; set; }
        public string FullPath { get; set; }
        public double SuggestedWidthMm { get; set; }
        public double SuggestedHeightMm { get; set; }
        public bool SuggestedRoll { get; set; }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    public static class HtmlTemplateEngine
    {
        private static readonly Regex VarRegex = new Regex(@"\{\{\s*([a-zA-Z0-9_\-]+)\s*\}\}", RegexOptions.Compiled);

        public static string GetTemplatesDir(ConfigStore store)
        {
            string dir = Path.Combine(store.BaseDir, "templates");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static void EnsureDefaultTemplates(ConfigStore store)
        {
            WriteDefaultTemplates(store, false);
        }

        public static int WriteDefaultTemplates(ConfigStore store, bool overwrite)
        {
            string dir = GetTemplatesDir(store);
            int written = 0;
            Dictionary<string, string> defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            defaults["van-don-72x105.html"] = GetShippingLabelTemplate();
            defaults["hoa-don-ban-hang.html"] = GetReceiptTemplate();
            defaults["phieu-bep-order.html"] = GetKitchenTicketTemplate();
            defaults["tem-gia-san-pham.html"] = GetPriceTagTemplate();
            defaults["phieu-thu-cod.html"] = GetDeliverySlipTemplate();

            foreach (KeyValuePair<string, string> kv in defaults)
            {
                string path = Path.Combine(dir, kv.Key);
                if (overwrite || !File.Exists(path))
                {
                    File.WriteAllText(path, kv.Value, Encoding.UTF8);
                    written++;
                }
            }
            return written;
        }

        public static List<HtmlTemplateItem> ListTemplates(ConfigStore store)
        {
            string dir = GetTemplatesDir(store);
            if (Directory.GetFiles(dir, "*.html").Length == 0)
            {
                WriteDefaultTemplates(store, false);
            }
            List<HtmlTemplateItem> list = new List<HtmlTemplateItem>();
            string[] files = Directory.GetFiles(dir, "*.html");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (string f in files)
            {
                string fname = Path.GetFileName(f);
                HtmlTemplateItem item = new HtmlTemplateItem();
                item.FileName = fname;
                item.FullPath = f;
                item.DisplayName = PrettifyName(fname);
                GuessSizeFromName(fname, item);
                list.Add(item);
            }
            return list;
        }

        private static string PrettifyName(string fileName)
        {
            string n = Path.GetFileNameWithoutExtension(fileName);
            if (n == "van-don-72x105") return "Vận đơn giao hàng (Chuẩn 72×105)";
            if (n == "hoa-don-ban-hang") return "Hóa đơn bán hàng (Mới - 72mm)";
            if (n == "phieu-bep-order") return "Phiếu bếp / Order (Mới - 72mm)";
            if (n == "tem-gia-san-pham") return "Tem giá & SKU (Mới - 72mm)";
            if (n == "phieu-thu-cod") return "Phiếu giao nhận & Thu tiền (72×105)";
            if (n == "van-don-74x105-a7") return "Vận đơn cũ (74×105 A7)";
            if (n == "hoa-don-80mm") return "Hóa đơn cũ (80mm)";
            if (n == "phieu-bep-80mm") return "Phiếu bếp cũ (80mm)";
            if (n == "tem-gia-50x30") return "Tem giá cũ (50×30)";
            return n.Replace('-', ' ').Replace('_', ' ');
        }

        private static void GuessSizeFromName(string fileName, HtmlTemplateItem item)
        {
            string low = fileName.ToLowerInvariant();
            if (low.Contains("74x105") || low.Contains("a7")) { item.SuggestedWidthMm = 74; item.SuggestedHeightMm = 105; item.SuggestedRoll = false; }
            else if (low.Contains("100x150") || low.Contains("a6")) { item.SuggestedWidthMm = 100; item.SuggestedHeightMm = 150; item.SuggestedRoll = false; }
            else if (low.Contains("50x30")) { item.SuggestedWidthMm = 50; item.SuggestedHeightMm = 30; item.SuggestedRoll = false; }
            else if (low.Contains("58")) { item.SuggestedWidthMm = 58; item.SuggestedHeightMm = 0; item.SuggestedRoll = true; }
            else { item.SuggestedWidthMm = 80; item.SuggestedHeightMm = 0; item.SuggestedRoll = true; }
        }

        public static List<string> ExtractVariables(string html)
        {
            List<string> vars = new List<string>();
            if (string.IsNullOrEmpty(html)) return vars;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in VarRegex.Matches(html))
            {
                string key = m.Groups[1].Value;
                if (!seen.Contains(key))
                {
                    seen.Add(key);
                    vars.Add(key);
                }
            }
            return vars;
        }

        public static string ApplyVariables(string html, Dictionary<string, string> values)
        {
            if (string.IsNullOrEmpty(html)) return "";
            if (values == null || values.Count == 0) return html;
            return VarRegex.Replace(html, delegate(Match m)
            {
                string key = m.Groups[1].Value;
                string val;
                if (values.TryGetValue(key, out val))
                {
                    return System.Net.WebUtility.HtmlEncode(val ?? "").Replace("\r\n", "<br>").Replace("\n", "<br>");
                }
                return m.Value;
            });
        }

        public static string WrapPreviewHtml(string html, double widthMm, double heightMm, bool isRoll)
        {
            return WrapPreviewHtml(html, widthMm, heightMm, isRoll, true);
        }

        public static string WrapPreviewHtml(string html, double widthMm, double heightMm, bool isRoll, bool forScreenPreview)
        {
            double safeW = widthMm >= 10 ? widthMm : 72;
            double safeH = (!isRoll && heightMm > 0) ? heightMm : 0;
            string wCss = safeW.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "mm";
            string hCss = safeH > 0 ? (safeH.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "mm") : "auto";
            string injectMeta = "<meta charset=\"utf-8\"><meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\">";

            string clean = html ?? "";
            if (clean.IndexOf("<html", StringComparison.OrdinalIgnoreCase) < 0)
            {
                clean = "<!doctype html><html><head>" + injectMeta +
                    "<style>body{margin:0;padding:2mm;background:#fff;color:#000;font-family:'Segoe UI',Arial,sans-serif;box-sizing:border-box;}</style>" +
                    "</head><body>" + clean + "</body></html>";
            }
            else if (clean.IndexOf("X-UA-Compatible", StringComparison.OrdinalIgnoreCase) < 0)
            {
                int headIdx = clean.IndexOf("<head>", StringComparison.OrdinalIgnoreCase);
                if (headIdx >= 0) clean = clean.Insert(headIdx + 6, injectMeta);
            }

            // Always strip template's hardcoded @page rules (e.g. "80mm auto" or "74mm 105mm")
            // so the user's configured custom paper size ALWAYS wins!
            clean = Regex.Replace(clean, @"@page\s*\{[^}]*\}", "", RegexOptions.IgnoreCase);

            string overrideStyle;
            if (forScreenPreview)
            {
                // Pure-white 100%-width preview so the WinForms paper frame controls exact scale
                // (never clips right edge on 125%/150% DPI or compact windows, and stays pure white if captured as fallback PNG!)
                overrideStyle =
                    "<style id=\"hado-preview-frame\">" +
                    "html,body{margin:0!important;padding:0!important;background:#fff!important;color:#000!important;width:100%!important;max-width:100%!important;box-sizing:border-box!important;}" +
                    "body{padding:2mm!important;}" +
                    "</style>";
            }
            else
            {
                // When isRoll / auto-height, use a tall single-page canvas (420mm) so long receipts never split
                // across 2 pages; PrintEngine trims dead white bottom space so the printer cuts right after content!
                string pdfH = safeH > 0 ? hCss : "420mm";
                overrideStyle =
                    "<style id=\"hado-page-override\">" +
                    "@page{size:" + wCss + " " + pdfH + "!important;margin:0!important;}" +
                    "*{-webkit-print-color-adjust:exact!important;print-color-adjust:exact!important;}" +
                    "html{margin:0!important;padding:0!important;background:#fff!important;width:" + wCss + "!important;}" +
                    "body{width:" + wCss + "!important;max-width:" + wCss + "!important;margin:0!important;padding:1.5mm!important;background:#fff!important;color:#000!important;box-sizing:border-box!important;}" +
                    "</style>";
            }

            int closeHead = clean.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
            if (closeHead >= 0) return clean.Insert(closeHead, overrideStyle);
            return overrideStyle + clean;
        }

        public static string FindHeadlessBrowserPath()
        {
            string[] candidates = new string[]
            {
                @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
                @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
                @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe"
            };
            foreach (string c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            return null;
        }

        public static byte[] RenderHtmlToPdfViaBrowser(string html, double widthMm, double heightMm, bool isRoll, out string error)
        {
            error = "";
            string browser = FindHeadlessBrowserPath();
            if (string.IsNullOrEmpty(browser))
            {
                error = "Không tìm thấy Microsoft Edge/Chrome để xuất PDF từ HTML.";
                return null;
            }

            string workDir = Path.Combine(Path.GetTempPath(), "hadoprint_html_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string profileDir = Path.Combine(workDir, "profile");
            Directory.CreateDirectory(profileDir);

            string htmlPath = Path.Combine(workDir, "doc.html");
            string pdfPath = Path.Combine(workDir, "doc.pdf");

            try
            {
                string fullHtml = WrapPreviewHtml(html, widthMm, heightMm, isRoll, false);

                File.WriteAllText(htmlPath, fullHtml, Encoding.UTF8);
                string fileUrl = "file:///" + htmlPath.Replace('\\', '/');

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = browser;
                psi.Arguments = string.Format(
                    "--headless=new --disable-gpu --no-first-run --no-default-browser-check --no-pdf-header-footer --user-data-dir=\"{0}\" --print-to-pdf=\"{1}\" \"{2}\"",
                    profileDir, pdfPath, fileUrl);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;

                using (Process p = Process.Start(psi))
                {
                    if (p == null || !p.WaitForExit(14000))
                    {
                        try { if (p != null) p.Kill(); } catch { }
                        error = "Trình duyệt render HTML quá thời gian chờ (14s).";
                        return null;
                    }
                }

                if (File.Exists(pdfPath) && new FileInfo(pdfPath).Length > 100)
                {
                    return File.ReadAllBytes(pdfPath);
                }
                error = "Không tạo được PDF từ mẫu HTML.";
                return null;
            }
            catch (Exception ex)
            {
                error = "Lỗi render HTML sang PDF: " + ex.Message;
                return null;
            }
            finally
            {
                try { if (Directory.Exists(workDir)) Directory.Delete(workDir, true); } catch { }
            }
        }

        public static byte[] CaptureWebBrowserPng(WebBrowser wb, double widthMm)
        {
            if (wb == null || wb.Document == null || wb.Document.Body == null) return null;
            // Exact CSS pixel width matching widthMm at 96 DPI (NO Max with control width,
            // which previously captured huge white space on the right and shrank the print to ~62%!).
            double cssWidthPx = widthMm / 25.4 * 96.0;
            int wPx = Math.Max(180, (int)Math.Round(cssWidthPx));
            Size oldSize = wb.Size;
            try
            {
                wb.Size = new Size(wPx, Math.Max(120, oldSize.Height));
                Application.DoEvents();
                Rectangle scrollRect = wb.Document.Body.ScrollRectangle;
                int hPx = Math.Max(120, Math.Min(3200, scrollRect.Height));
                wb.Size = new Size(wPx, hPx);
                Application.DoEvents();

                using (Bitmap raw = new Bitmap(wPx, hPx, PixelFormat.Format24bppRgb))
                {
                    wb.DrawToBitmap(raw, new Rectangle(0, 0, wPx, hPx));
                    // Trim dead white horizontal/bottom padding so the template fills the 72mm head symmetrically!
                    using (Bitmap trimmed = PdfAndImageRenderer.TrimWhiteMargins(raw, 235, 6))
                    using (MemoryStream ms = new MemoryStream())
                    {
                        trimmed.Save(ms, ImageFormat.Png);
                        return ms.ToArray();
                    }
                }
            }
            finally
            {
                wb.Size = oldSize;
            }
        }

        private static string GetShippingLabelTemplate()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" +
                "* { box-sizing: border-box; font-family: 'Segoe UI', Arial, sans-serif; }\r\n" +
                "body { margin: 0; padding: 1.5mm; color: #000; background: #fff; font-size: 8.8pt; line-height: 1.3; }\r\n" +
                ".card { border: 2px solid #000; }\r\n" +
                ".hdr { display: flex; justify-content: space-between; align-items: center; padding: 2mm 2.5mm; border-bottom: 2px solid #000; }\r\n" +
                ".brand { font-size: 14pt; font-weight: bold; letter-spacing: 0.5px; text-transform: uppercase; }\r\n" +
                ".dt { font-size: 7.5pt; font-weight: 700; text-align: right; }\r\n" +
                ".route { font-size: 15pt; font-weight: bold; text-align: center; padding: 1.8mm 2mm; border-bottom: 1.5px solid #000; letter-spacing: 0.8px; }\r\n" +
                ".code { font-family: Consolas, monospace; font-size: 10.5pt; font-weight: 700; text-align: center; padding: 1.6mm; border-bottom: 1px dashed #000; letter-spacing: 1px; }\r\n" +
                ".sec { padding: 2mm 2.5mm; border-bottom: 1px solid #000; }\r\n" +
                ".lbl { font-size: 6.8pt; font-weight: 800; text-transform: uppercase; letter-spacing: 0.4px; margin-bottom: 0.8mm; }\r\n" +
                ".to-name { font-size: 11.5pt; font-weight: bold; }\r\n" +
                ".to-phone { font-size: 10.5pt; font-weight: 800; margin: 0.5mm 0; }\r\n" +
                ".cod { background: #000; color: #fff; text-align: center; padding: 2.5mm 2mm; font-size: 14pt; font-weight: bold; letter-spacing: 0.3px; }\r\n" +
                ".ftr { display: flex; justify-content: space-between; padding: 1.8mm 2.5mm; font-size: 7.8pt; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"card\">\r\n" +
                "  <div class=\"hdr\"><span class=\"brand\">{{carrier}}</span><span class=\"dt\">{{date}}</span></div>\r\n" +
                "  <div class=\"route\">{{route_code}}</div>\r\n" +
                "  <div class=\"code\">{{order_id}}</div>\r\n" +
                "  <div class=\"sec\"><div class=\"lbl\">Từ (Người gửi)</div><b>{{shop_name}}</b> • {{shop_phone}}</div>\r\n" +
                "  <div class=\"sec\"><div class=\"lbl\">Đến (Người nhận)</div><div class=\"to-name\">{{customer}}</div><div class=\"to-phone\">{{phone}}</div><div>{{address}}</div></div>\r\n" +
                "  <div class=\"sec\"><div class=\"lbl\">Nội dung hàng</div><b>{{items}}</b></div>\r\n" +
                "  <div class=\"cod\">THU HỘ: {{cod}}</div>\r\n" +
                "  <div class=\"ftr\"><span><b>Lưu ý:</b> {{note}}</span></div>\r\n" +
                "</div>\r\n</body></html>";
        }

        private static string GetReceiptTemplate()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" +
                "* { box-sizing: border-box; font-family: 'Segoe UI', Arial, sans-serif; }\r\n" +
                "body { margin: 0; padding: 2mm; color: #000; background: #fff; font-size: 8.8pt; line-height: 1.32; }\r\n" +
                ".c { text-align: center; } .r { text-align: right; } .b { font-weight: 700; }\r\n" +
                ".shop { font-size: 14pt; font-weight: bold; letter-spacing: 0.4px; text-transform: uppercase; }\r\n" +
                ".sub { font-size: 8pt; margin-top: 0.8mm; }\r\n" +
                ".title { font-size: 11.5pt; font-weight: bold; border-top: 2px solid #000; border-bottom: 2px solid #000; padding: 1.5mm 0; margin: 2.5mm 0 2mm; letter-spacing: 0.6px; }\r\n" +
                ".meta { font-size: 8pt; margin-bottom: 2mm; }\r\n" +
                "table { width: 100%; border-collapse: collapse; font-size: 8.6pt; }\r\n" +
                "th { border-top: 1px solid #000; border-bottom: 1.5px solid #000; padding: 1.2mm 0; text-align: left; font-weight: 800; }\r\n" +
                "td { padding: 1.4mm 0; border-bottom: 1px dashed #000; vertical-align: top; }\r\n" +
                ".tot { display: flex; justify-content: space-between; align-items: center; background: #000; color: #fff; padding: 2mm 2.5mm; margin-top: 2.5mm; font-size: 12.5pt; font-weight: bold; }\r\n" +
                ".note { margin-top: 2.5mm; padding-top: 1.8mm; border-top: 1px dashed #000; text-align: center; font-size: 8pt; font-weight: 600; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"c shop\">{{shop_name}}</div>\r\n" +
                "<div class=\"c sub\">{{address}}<br>ĐT: <b>{{shop_phone}}</b></div>\r\n" +
                "<div class=\"c title\">HÓA ĐƠN BÁN HÀNG</div>\r\n" +
                "<div class=\"meta\">Mã: <b>{{order_id}}</b> • {{date}}<br>Khách: <b>{{customer}}</b> ({{phone}})</div>\r\n" +
                "<table><thead><tr><th>Sản phẩm</th><th class=\"c\" style=\"width:12mm\">SL</th><th class=\"r\" style=\"width:20mm\">Thành tiền</th></tr></thead>\r\n" +
                "<tbody>\r\n" +
                "<tr><td>{{items}}</td><td class=\"c\"><b>{{qty}}</b></td><td class=\"r\"><b>{{total}}</b></td></tr>\r\n" +
                "</tbody></table>\r\n" +
                "<div class=\"tot\"><span>TỔNG CỘNG</span><span>{{total}}</span></div>\r\n" +
                "<div class=\"note\">{{note}}<br>Xin cảm ơn & hẹn gặp lại quý khách!</div>\r\n" +
                "</body></html>";
        }

        private static string GetKitchenTicketTemplate()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" +
                "* { box-sizing: border-box; font-family: 'Segoe UI', Arial, sans-serif; }\r\n" +
                "body { margin: 0; padding: 2mm; color: #000; background: #fff; }\r\n" +
                ".ban { background: #000; color: #fff; text-align: center; padding: 3mm 2mm; font-size: 22pt; font-weight: bold; letter-spacing: 1px; }\r\n" +
                ".meta { text-align: center; font-size: 8.5pt; font-weight: 700; padding: 1.8mm 0; border-bottom: 2px solid #000; }\r\n" +
                ".items { font-size: 13pt; font-weight: 800; line-height: 1.5; padding: 3mm 1mm; border-bottom: 1.5px dashed #000; }\r\n" +
                ".note { margin-top: 2.5mm; border: 2px solid #000; padding: 2mm; font-size: 10.5pt; font-weight: 700; }\r\n" +
                ".note-lbl { font-size: 7.5pt; text-transform: uppercase; letter-spacing: 0.5px; margin-bottom: 0.8mm; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"ban\">BÀN {{table}}</div>\r\n" +
                "<div class=\"meta\">ORDER #{{order_id}} • {{date}}</div>\r\n" +
                "<div class=\"items\">{{items}}</div>\r\n" +
                "<div class=\"note\"><div class=\"note-lbl\">Ghi chú bếp / pha chế</div>{{note}}</div>\r\n" +
                "</body></html>";
        }

        private static string GetPriceTagTemplate()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" +
                "* { box-sizing: border-box; font-family: 'Segoe UI', Arial, sans-serif; text-align: center; }\r\n" +
                "body { margin: 0; padding: 2mm; color: #000; background: #fff; }\r\n" +
                ".card { border: 2px solid #000; padding: 3mm 2mm; }\r\n" +
                ".shop { font-size: 8pt; font-weight: 800; text-transform: uppercase; letter-spacing: 0.6px; border-bottom: 1px dashed #000; padding-bottom: 1.2mm; margin-bottom: 2mm; }\r\n" +
                ".name { font-size: 12pt; font-weight: bold; line-height: 1.25; margin-bottom: 2.5mm; }\r\n" +
                ".price { background: #000; color: #fff; font-size: 20pt; font-weight: bold; padding: 2.5mm 1mm; letter-spacing: 0.4px; margin-bottom: 2.2mm; }\r\n" +
                ".sku { font-family: Consolas, monospace; font-size: 9.5pt; font-weight: 700; letter-spacing: 0.8px; }\r\n" +
                ".note { font-size: 8pt; margin-top: 1.5mm; font-weight: 600; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"card\">\r\n" +
                "  <div class=\"shop\">{{shop_name}}</div>\r\n" +
                "  <div class=\"name\">{{product_name}}</div>\r\n" +
                "  <div class=\"price\">{{price}}</div>\r\n" +
                "  <div class=\"sku\">SKU: {{sku}}</div>\r\n" +
                "  <div class=\"note\">{{note}}</div>\r\n" +
                "</div>\r\n</body></html>";
        }

        private static string GetDeliverySlipTemplate()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" +
                "* { box-sizing: border-box; font-family: 'Segoe UI', Arial, sans-serif; }\r\n" +
                "body { margin: 0; padding: 1.8mm; color: #000; background: #fff; font-size: 8.8pt; line-height: 1.32; }\r\n" +
                ".box { border: 2px solid #000; }\r\n" +
                ".top { background: #000; color: #fff; text-align: center; padding: 2mm; font-size: 11.5pt; font-weight: bold; letter-spacing: 0.6px; }\r\n" +
                ".row { padding: 2mm 2.5mm; border-bottom: 1px solid #000; }\r\n" +
                ".lbl { font-size: 6.8pt; font-weight: 800; text-transform: uppercase; letter-spacing: 0.4px; margin-bottom: 0.6mm; }\r\n" +
                ".amt { text-align: center; font-size: 15pt; font-weight: bold; padding: 2.2mm; border-bottom: 1.5px solid #000; }\r\n" +
                ".sigs { display: flex; justify-content: space-between; text-align: center; font-size: 7.8pt; font-weight: 700; padding: 2mm 3mm 9mm; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"box\">\r\n" +
                "  <div class=\"top\">PHIẾU GIAO NHẬN & THU TIỀN</div>\r\n" +
                "  <div class=\"row\"><b>{{shop_name}}</b> • ĐT: {{shop_phone}}<br>Mã đơn: <b>{{order_id}}</b> | {{date}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Khách hàng</div><b style=\"font-size:10.5pt\">{{customer}}</b> — <b>{{phone}}</b><br>{{address}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Hàng hóa</div><b>{{items}}</b></div>\r\n" +
                "  <div class=\"amt\">CẦN THU: {{cod}}</div>\r\n" +
                "  <div class=\"row\" style=\"font-size:8pt\"><b>Ghi chú:</b> {{note}}</div>\r\n" +
                "  <div class=\"sigs\"><span>Người giao<br>(Ký, ghi rõ tên)</span><span>Người nhận<br>(Ký, xác nhận)</span></div>\r\n" +
                "</div>\r\n</body></html>";
        }
    }
}
