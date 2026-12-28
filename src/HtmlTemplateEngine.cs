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

        private static readonly string[] LegacyBuiltInTemplates = new string[]
        {
            "van-don-74x105-a7.html", "hoa-don-80mm.html", "phieu-bep-80mm.html", "tem-gia-50x30.html",
            "van-don-72x105.html", "hoa-don-ban-hang.html", "phieu-bep-order.html", "tem-gia-san-pham.html", "phieu-thu-cod.html"
        };

        public static void EnsureDefaultTemplates(ConfigStore store)
        {
            WriteDefaultTemplates(store, false);
        }

        public static int WriteDefaultTemplates(ConfigStore store, bool overwrite)
        {
            string dir = GetTemplatesDir(store);
            if (overwrite)
            {
                foreach (string oldName in LegacyBuiltInTemplates)
                {
                    string oldPath = Path.Combine(dir, oldName);
                    try { if (File.Exists(oldPath)) File.Delete(oldPath); } catch { }
                }
            }

            int written = 0;
            Dictionary<string, string> defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            defaults["01-van-don-chuyen-phat.html"] = GetTemplate01Shipping();
            defaults["02-hoa-don-ban-le.html"] = GetTemplate02RetailReceipt();
            defaults["03-hoa-don-cafe-tra-sua.html"] = GetTemplate03CafeReceipt();
            defaults["04-phieu-bep-order.html"] = GetTemplate04KitchenOrder();
            defaults["05-phieu-giao-hang-cod.html"] = GetTemplate05DeliveryCod();
            defaults["06-tem-tra-sua-ly.html"] = GetTemplate06CupSticker();
            defaults["07-tem-gia-san-pham.html"] = GetTemplate07PriceTag();
            defaults["08-phieu-tam-tinh.html"] = GetTemplate08PreBill();
            defaults["09-phieu-hen-bao-hanh.html"] = GetTemplate09WarrantySlip();
            defaults["10-phieu-thu-chi.html"] = GetTemplate10PaymentReceipt();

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
            if (n == "01-van-don-chuyen-phat") return "01. Vận đơn Giao hàng (SPX / GHN)";
            if (n == "02-hoa-don-ban-le") return "02. Hóa đơn Bán lẻ / Shop";
            if (n == "03-hoa-don-cafe-tra-sua") return "03. Hóa đơn Cà phê / Trà sữa";
            if (n == "04-phieu-bep-order") return "04. Phiếu Bếp / Pha chế";
            if (n == "05-phieu-giao-hang-cod") return "05. Phiếu Giao nhận & Thu COD";
            if (n == "06-tem-tra-sua-ly") return "06. Tem dán Ly Trà sữa / Cà phê";
            if (n == "07-tem-gia-san-pham") return "07. Tem Giá & Mã SKU";
            if (n == "08-phieu-tam-tinh") return "08. Phiếu Tạm tính (Nhà hàng)";
            if (n == "09-phieu-hen-bao-hanh") return "09. Phiếu Tiếp nhận / Bảo hành";
            if (n == "10-phieu-thu-chi") return "10. Biên lai Thu tiền / Đặt cọc";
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

        private const string BaseCss =
            "* { box-sizing: border-box; font-family: 'Segoe UI', Arial, sans-serif; }\r\n" +
            "body { margin: 0; padding: 1.5mm; color: #000; background: #fff; font-size: 8.6pt; line-height: 1.35; }\r\n" +
            ".c { text-align: center; } .r { text-align: right; } .b { font-weight: 600; }\r\n" +
            ".hr { border-top: 1px dashed #000; margin: 2mm 0; }\r\n" +
            ".hrs { border-top: 1px solid #000; margin: 2mm 0; }\r\n" +
            ".lbl { font-size: 6.8pt; text-transform: uppercase; letter-spacing: 0.5px; margin-bottom: 0.6mm; }\r\n" +
            ".mono { font-family: Consolas, monospace; letter-spacing: 0.6px; }\r\n";

        private static string GetTemplate01Shipping()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" + BaseCss +
                ".frame { border: 1px solid #000; }\r\n" +
                ".row { padding: 1.8mm 2.2mm; border-bottom: 1px solid #000; }\r\n" +
                ".row:last-child { border-bottom: none; }\r\n" +
                ".hdr { display: flex; justify-content: space-between; align-items: baseline; }\r\n" +
                ".brand { font-size: 12.5pt; font-weight: 700; letter-spacing: 0.4px; }\r\n" +
                ".route { font-size: 13pt; font-weight: 700; text-align: center; letter-spacing: 0.8px; padding: 1.5mm 2mm; border-bottom: 1px solid #000; }\r\n" +
                ".cod { border-top: 1px solid #000; border-bottom: 1px solid #000; padding: 2mm; text-align: center; font-size: 12pt; font-weight: 700; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"frame\">\r\n" +
                "  <div class=\"row hdr\"><span class=\"brand\">{{carrier}}</span><span style=\"font-size:7.5pt\">{{date}}</span></div>\r\n" +
                "  <div class=\"route\">{{route_code}}</div>\r\n" +
                "  <div class=\"row c mono\" style=\"font-size:9.8pt;border-bottom:1px dashed #000\">{{order_id}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Từ (Người gửi)</div><span class=\"b\">{{shop_name}}</span> • {{shop_phone}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Đến (Người nhận)</div><div class=\"b\" style=\"font-size:10.2pt\">{{customer}}</div><div>{{phone}}</div><div>{{address}}</div></div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Nội dung hàng</div>{{items}}</div>\r\n" +
                "  <div class=\"cod\">THU HỘ (COD): {{cod}}</div>\r\n" +
                "  <div class=\"row\" style=\"font-size:7.8pt\"><span class=\"b\">Ghi chú:</span> {{note}}</div>\r\n" +
                "</div>\r\n</body></html>";
        }

        private static string GetTemplate02RetailReceipt()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" + BaseCss +
                ".shop { font-size: 12pt; font-weight: 700; letter-spacing: 0.4px; }\r\n" +
                ".title { font-size: 10.5pt; font-weight: 600; letter-spacing: 0.8px; padding: 1.4mm 0; border-top: 1px solid #000; border-bottom: 1px solid #000; margin: 2mm 0; }\r\n" +
                "table { width: 100%; border-collapse: collapse; font-size: 8.4pt; }\r\n" +
                "th { border-bottom: 1px solid #000; padding: 1.2mm 0; text-align: left; font-weight: 600; }\r\n" +
                "td { padding: 1.3mm 0; border-bottom: 1px dashed #000; vertical-align: top; }\r\n" +
                ".tot { display: flex; justify-content: space-between; font-size: 11pt; font-weight: 700; padding: 1.8mm 0; border-bottom: 1px solid #000; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"c shop\">{{shop_name}}</div>\r\n" +
                "<div class=\"c\" style=\"font-size:7.8pt\">{{address}}<br>ĐT: {{shop_phone}}</div>\r\n" +
                "<div class=\"c title\">HÓA ĐƠN BÁN HÀNG</div>\r\n" +
                "<div style=\"font-size:8pt\">Số: <span class=\"mono b\">{{order_id}}</span><br>Ngày: {{date}} • TN: {{cashier}}<br>Khách: {{customer}} ({{phone}})</div>\r\n" +
                "<div class=\"hrs\"></div>\r\n" +
                "<table><thead><tr><th>Sản phẩm</th><th class=\"c\" style=\"width:10mm\">SL</th><th class=\"r\" style=\"width:19mm\">Thành tiền</th></tr></thead>\r\n" +
                "<tbody><tr><td>{{items}}</td><td class=\"c\">{{qty}}</td><td class=\"r\">{{total}}</td></tr></tbody></table>\r\n" +
                "<div style=\"display:flex;justify-content:space-between;font-size:8.2pt;padding:1.2mm 0\"><span>Giảm giá:</span><span>{{discount}}</span></div>\r\n" +
                "<div class=\"tot\"><span>TỔNG THANH TOÁN</span><span>{{total}}</span></div>\r\n" +
                "<div class=\"c\" style=\"font-size:7.8pt;margin-top:2mm\">{{note}}<br>Cảm ơn quý khách &amp; hẹn gặp lại!</div>\r\n" +
                "</body></html>";
        }

        private static string GetTemplate03CafeReceipt()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" + BaseCss +
                ".shop { font-size: 12pt; font-weight: 700; }\r\n" +
                ".ticket { border: 1px solid #000; padding: 1.5mm; margin: 2mm 0; display: flex; justify-content: space-between; align-items: center; }\r\n" +
                ".tot { display: flex; justify-content: space-between; font-size: 11pt; font-weight: 700; border-top: 1px solid #000; border-bottom: 1px solid #000; padding: 1.8mm 0; margin: 2mm 0; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"c shop\">{{shop_name}}</div>\r\n" +
                "<div class=\"c\" style=\"font-size:7.8pt\">{{address}} • {{shop_phone}}</div>\r\n" +
                "<div class=\"ticket\"><span>Bàn / Số: <b style=\"font-size:11pt\">{{table}}</b></span><span class=\"mono\" style=\"font-size:8pt\">#{{order_id}}</span></div>\r\n" +
                "<div style=\"font-size:7.8pt;margin-bottom:1.5mm\">{{date}} • Thu ngân: {{cashier}}</div>\r\n" +
                "<div class=\"hr\"></div>\r\n" +
                "<div style=\"font-size:9pt;padding:1mm 0\">{{items}}</div>\r\n" +
                "<div style=\"font-size:8pt;padding:1mm 0\">Ghi chú: {{note}}</div>\r\n" +
                "<div class=\"tot\"><span>TỔNG CỘNG ({{qty}} món)</span><span>{{total}}</span></div>\r\n" +
                "<div class=\"c\" style=\"font-size:7.8pt\">Chúc quý khách ngon miệng!</div>\r\n" +
                "</body></html>";
        }

        private static string GetTemplate04KitchenOrder()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" + BaseCss +
                ".ban { border: 1px solid #000; text-align: center; padding: 2.2mm; font-size: 16pt; font-weight: 700; letter-spacing: 0.8px; }\r\n" +
                ".meta { text-align: center; font-size: 8.2pt; padding: 1.6mm 0; border-bottom: 1px solid #000; }\r\n" +
                ".items { font-size: 11pt; line-height: 1.5; padding: 2.5mm 0.5mm; border-bottom: 1px dashed #000; }\r\n" +
                ".note { margin-top: 2mm; border: 1px solid #000; padding: 1.8mm; font-size: 9.5pt; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"ban\">BÀN {{table}}</div>\r\n" +
                "<div class=\"meta\">Phiếu #{{order_id}} • {{date}}</div>\r\n" +
                "<div class=\"items\">{{items}}</div>\r\n" +
                "<div class=\"note\"><div class=\"lbl\">Lưu ý bếp / pha chế</div>{{note}}</div>\r\n" +
                "</body></html>";
        }

        private static string GetTemplate05DeliveryCod()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" + BaseCss +
                ".box { border: 1px solid #000; }\r\n" +
                ".top { text-align: center; padding: 1.8mm; font-size: 10.5pt; font-weight: 700; letter-spacing: 0.6px; border-bottom: 1px solid #000; }\r\n" +
                ".row { padding: 1.8mm 2.2mm; border-bottom: 1px solid #000; }\r\n" +
                ".amt { text-align: center; font-size: 12.5pt; font-weight: 700; padding: 2mm; border-bottom: 1px solid #000; }\r\n" +
                ".sigs { display: flex; justify-content: space-between; text-align: center; font-size: 7.6pt; padding: 1.8mm 4mm 8mm; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"box\">\r\n" +
                "  <div class=\"top\">PHIẾU GIAO NHẬN &amp; THU TIỀN</div>\r\n" +
                "  <div class=\"row\"><span class=\"b\">{{shop_name}}</span> • {{shop_phone}}<br>Mã đơn: <span class=\"mono\">{{order_id}}</span> • {{date}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Khách hàng</div><span class=\"b\" style=\"font-size:10pt\">{{customer}}</span> — {{phone}}<br>{{address}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Sản phẩm</div>{{items}}</div>\r\n" +
                "  <div class=\"amt\">CẦN THU: {{cod}}</div>\r\n" +
                "  <div class=\"row\" style=\"font-size:7.8pt\">Ghi chú: {{note}}</div>\r\n" +
                "  <div class=\"sigs\"><span>Người giao<br>(Ký, ghi rõ tên)</span><span>Người nhận<br>(Ký xác nhận)</span></div>\r\n" +
                "</div>\r\n</body></html>";
        }

        private static string GetTemplate06CupSticker()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" + BaseCss +
                ".box { border: 1px solid #000; padding: 2mm; }\r\n" +
                ".top { display: flex; justify-content: space-between; font-size: 7.8pt; border-bottom: 1px dashed #000; padding-bottom: 1mm; margin-bottom: 1.5mm; }\r\n" +
                ".prod { font-size: 11.5pt; font-weight: 700; margin-bottom: 1.2mm; }\r\n" +
                ".opt { font-size: 8.8pt; margin-bottom: 1.5mm; }\r\n" +
                ".bot { display: flex; justify-content: space-between; font-size: 8pt; border-top: 1px dashed #000; padding-top: 1mm; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"box\">\r\n" +
                "  <div class=\"top\"><span class=\"b\">{{shop_name}}</span><span class=\"mono\">#{{order_id}}</span></div>\r\n" +
                "  <div class=\"prod\">{{product_name}}</div>\r\n" +
                "  <div class=\"opt\">{{note}}</div>\r\n" +
                "  <div class=\"bot\"><span>Bàn/Khách: {{customer}}</span><span class=\"b\">{{price}}</span></div>\r\n" +
                "</div>\r\n</body></html>";
        }

        private static string GetTemplate07PriceTag()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" + BaseCss +
                ".card { border: 1px solid #000; padding: 2.5mm 2mm; text-align: center; }\r\n" +
                ".shop { font-size: 7.6pt; text-transform: uppercase; letter-spacing: 0.6px; border-bottom: 1px dashed #000; padding-bottom: 1mm; margin-bottom: 1.8mm; }\r\n" +
                ".name { font-size: 11pt; font-weight: 600; margin-bottom: 2mm; }\r\n" +
                ".price { border: 1px solid #000; font-size: 16pt; font-weight: 700; padding: 1.8mm 1mm; margin-bottom: 1.8mm; }\r\n" +
                ".sku { font-size: 8.8pt; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"card\">\r\n" +
                "  <div class=\"shop\">{{shop_name}}</div>\r\n" +
                "  <div class=\"name\">{{product_name}}</div>\r\n" +
                "  <div class=\"price\">{{price}}</div>\r\n" +
                "  <div class=\"sku mono\">SKU: {{sku}}</div>\r\n" +
                "  <div style=\"font-size:7.6pt;margin-top:1mm\">{{note}}</div>\r\n" +
                "</div>\r\n</body></html>";
        }

        private static string GetTemplate08PreBill()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" + BaseCss +
                ".title { font-size: 11pt; font-weight: 700; letter-spacing: 0.6px; border-top: 1px solid #000; border-bottom: 1px solid #000; padding: 1.4mm 0; margin: 1.8mm 0; }\r\n" +
                ".tot { display: flex; justify-content: space-between; font-size: 11.5pt; font-weight: 700; border-top: 1px solid #000; border-bottom: 1px solid #000; padding: 1.8mm 0; margin: 2mm 0; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"c b\" style=\"font-size:11pt\">{{shop_name}}</div>\r\n" +
                "<div class=\"c title\">PHIẾU TẠM TÍNH</div>\r\n" +
                "<div style=\"display:flex;justify-content:space-between;font-size:8.4pt\"><span>Bàn: <b>{{table}}</b></span><span>{{date}}</span></div>\r\n" +
                "<div class=\"hr\"></div>\r\n" +
                "<div style=\"font-size:8.8pt\">{{items}}</div>\r\n" +
                "<div class=\"tot\"><span>TẠM TÍNH</span><span>{{total}}</span></div>\r\n" +
                "<div class=\"c\" style=\"font-size:7.5pt\">Phiếu tạm tính dùng để kiểm tra trước khi thanh toán.</div>\r\n" +
                "</body></html>";
        }

        private static string GetTemplate09WarrantySlip()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" + BaseCss +
                ".box { border: 1px solid #000; }\r\n" +
                ".hdr { text-align: center; padding: 1.8mm; border-bottom: 1px solid #000; }\r\n" +
                ".row { padding: 1.6mm 2.2mm; border-bottom: 1px dashed #000; }\r\n" +
                ".row:last-child { border-bottom: none; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"box\">\r\n" +
                "  <div class=\"hdr\"><div class=\"b\" style=\"font-size:10.5pt\">{{shop_name}}</div><div style=\"font-size:7.6pt\">{{shop_phone}} • {{address}}</div><div class=\"b\" style=\"font-size:9.5pt;margin-top:1mm\">PHIẾU TIẾP NHẬN / BẢO HÀNH</div></div>\r\n" +
                "  <div class=\"row\">Mã phiếu: <span class=\"mono b\">{{order_id}}</span><br>Ngày nhận: {{date}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Khách hàng</div><span class=\"b\">{{customer}}</span> • {{phone}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Thiết bị / Sản phẩm</div>{{product_name}} (SKU: {{sku}})</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Tình trạng &amp; Ghi chú</div>{{note}}</div>\r\n" +
                "  <div class=\"row\" style=\"display:flex;justify-content:space-between\"><span>Chi phí dự kiến:</span><span class=\"b\">{{total}}</span></div>\r\n" +
                "  <div class=\"row c\" style=\"font-size:7.5pt;padding-bottom:7mm\">Quý khách vui lòng giữ phiếu để nhận lại máy.</div>\r\n" +
                "</div>\r\n</body></html>";
        }

        private static string GetTemplate10PaymentReceipt()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" + BaseCss +
                ".box { border: 1px solid #000; }\r\n" +
                ".top { text-align: center; padding: 1.8mm; border-bottom: 1px solid #000; font-size: 10.5pt; font-weight: 700; letter-spacing: 0.5px; }\r\n" +
                ".row { padding: 1.7mm 2.2mm; border-bottom: 1px dashed #000; }\r\n" +
                ".amt { text-align: center; padding: 2mm; border-bottom: 1px solid #000; font-size: 12pt; font-weight: 700; }\r\n" +
                ".sigs { display: flex; justify-content: space-between; text-align: center; font-size: 7.6pt; padding: 1.8mm 4mm 8mm; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"box\">\r\n" +
                "  <div class=\"top\">BIÊN LAI THU TIỀN</div>\r\n" +
                "  <div class=\"row\"><span class=\"b\">{{shop_name}}</span> • {{shop_phone}}<br>Số: <span class=\"mono\">{{order_id}}</span> • {{date}}</div>\r\n" +
                "  <div class=\"row\">Người nộp: <span class=\"b\">{{customer}}</span> ({{phone}})<br>Địa chỉ: {{address}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Nội dung thu</div>{{items}}</div>\r\n" +
                "  <div class=\"amt\">SỐ TIỀN: {{total}}</div>\r\n" +
                "  <div class=\"sigs\"><span>Người lập ({{cashier}})</span><span>Người nộp tiền</span></div>\r\n" +
                "</div>\r\n</body></html>";
        }
    }
}
