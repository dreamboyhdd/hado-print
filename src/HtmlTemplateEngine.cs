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
            string dir = GetTemplatesDir(store);
            string[] existing = Directory.GetFiles(dir, "*.html");
            if (existing.Length > 0) return;

            File.WriteAllText(Path.Combine(dir, "van-don-74x105-a7.html"), GetShippingLabelA7Template(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(dir, "hoa-don-80mm.html"), GetReceipt80mmTemplate(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(dir, "phieu-bep-80mm.html"), GetKitchenTicket80mmTemplate(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(dir, "tem-gia-50x30.html"), GetPriceTag50x30Template(), Encoding.UTF8);
        }

        public static List<HtmlTemplateItem> ListTemplates(ConfigStore store)
        {
            EnsureDefaultTemplates(store);
            string dir = GetTemplatesDir(store);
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
            if (n == "van-don-74x105-a7") return "Vận đơn 74 x 105 mm (A7 - XP-80C)";
            if (n == "hoa-don-80mm") return "Hóa đơn bán hàng 80mm (K80)";
            if (n == "phieu-bep-80mm") return "Phiếu bếp / Order 80mm";
            if (n == "tem-gia-50x30") return "Tem giá sản phẩm 50 x 30 mm";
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
            string wCss = widthMm.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "mm";
            string hCss = (isRoll || heightMm <= 0) ? "auto" : (heightMm.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "mm");
            string injectHead = "<meta charset=\"utf-8\"><meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\">";

            if (html.IndexOf("<html", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (html.IndexOf("X-UA-Compatible", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    int headIdx = html.IndexOf("<head>", StringComparison.OrdinalIgnoreCase);
                    if (headIdx >= 0) return html.Insert(headIdx + 6, injectHead);
                }
                return html;
            }

            return "<!doctype html><html><head>" + injectHead +
                "<style>html,body{margin:0;padding:0;background:#fff;color:#000;font-family:'Segoe UI',Arial,sans-serif;} .page{width:" + wCss + ";min-height:" + hCss + ";box-sizing:border-box;padding:2mm;}</style>" +
                "</head><body><div class=\"page\">" + html + "</div></body></html>";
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
                string wStr = widthMm.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                string hStr = (isRoll || heightMm <= 0) ? "200" : heightMm.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                string pageStyle = string.Format("<style>@page{{size:{0}mm {1}mm;margin:0;}}</style>", wStr, hStr);
                string fullHtml = WrapPreviewHtml(html, widthMm, heightMm, isRoll);
                if (fullHtml.IndexOf("@page", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    int closeHead = fullHtml.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
                    if (closeHead >= 0) fullHtml = fullHtml.Insert(closeHead, pageStyle);
                }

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
            int wPx = Math.Max(300, (int)Math.Round(widthMm / 25.4 * 96.0 * 1.5));
            Rectangle scrollRect = wb.Document.Body.ScrollRectangle;
            int hPx = Math.Max(150, Math.Min(2800, scrollRect.Height));
            Size oldSize = wb.Size;
            try
            {
                wb.Size = new Size(Math.Max(wPx, oldSize.Width), hPx);
                Application.DoEvents();
                using (Bitmap bmp = new Bitmap(wb.Width, hPx, PixelFormat.Format24bppRgb))
                {
                    wb.DrawToBitmap(bmp, new Rectangle(0, 0, wb.Width, hPx));
                    using (MemoryStream ms = new MemoryStream())
                    {
                        bmp.Save(ms, ImageFormat.Png);
                        return ms.ToArray();
                    }
                }
            }
            finally
            {
                wb.Size = oldSize;
            }
        }

        private static string GetShippingLabelA7Template()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" +
                "@page { size: 74mm 105mm; margin: 0; }\r\n" +
                "* { box-sizing: border-box; font-family: 'Segoe UI', Arial, sans-serif; }\r\n" +
                "body { margin: 0; padding: 2.5mm; width: 74mm; color: #000; background: #fff; font-size: 9pt; }\r\n" +
                ".box { border: 1.5px solid #000; }\r\n" +
                ".row { border-bottom: 1px solid #000; padding: 2mm; }\r\n" +
                ".row:last-child { border-bottom: none; }\r\n" +
                ".hdr { display: flex; justify-content: space-between; align-items: center; font-weight: bold; }\r\n" +
                ".brand { font-size: 13pt; }\r\n" +
                ".lbl { font-size: 7pt; text-transform: uppercase; font-weight: bold; margin-bottom: 1mm; }\r\n" +
                ".cod { font-size: 14pt; font-weight: bold; text-align: center; padding: 2.5mm 1mm; }\r\n" +
                ".code { font-family: Consolas, monospace; font-size: 11pt; font-weight: bold; text-align: center; letter-spacing: 1px; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"box\">\r\n" +
                "  <div class=\"row hdr\"><span class=\"brand\">{{carrier}}</span><span>{{date}}</span></div>\r\n" +
                "  <div class=\"row code\">{{order_id}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Từ (Người gửi):</div><b>{{shop_name}}</b><br>{{shop_phone}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Đến (Người nhận):</div><b style=\"font-size:10.5pt\">{{customer}}</b><br><b>{{phone}}</b><br>{{address}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Sản phẩm:</div>{{items}}</div>\r\n" +
                "  <div class=\"row cod\">THU HỘ (COD): {{cod}}</div>\r\n" +
                "  <div class=\"row\"><div class=\"lbl\">Ghi chú:</div>{{note}}</div>\r\n" +
                "</div>\r\n</body></html>";
        }

        private static string GetReceipt80mmTemplate()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" +
                "@page { size: 80mm auto; margin: 0; }\r\n" +
                "* { box-sizing: border-box; font-family: 'Segoe UI', Arial, sans-serif; }\r\n" +
                "body { margin: 0; padding: 3mm; width: 72mm; color: #000; background: #fff; font-size: 9pt; }\r\n" +
                ".c { text-align: center; } .b { font-weight: bold; } .r { text-align: right; }\r\n" +
                ".line { border-top: 1px dashed #000; margin: 2mm 0; }\r\n" +
                "table { width: 100%; border-collapse: collapse; font-size: 8.8pt; }\r\n" +
                "th { border-bottom: 1px solid #000; text-align: left; padding: 1mm 0; }\r\n" +
                "td { padding: 1mm 0; vertical-align: top; }\r\n" +
                ".tot { font-size: 11.5pt; font-weight: bold; display: flex; justify-content: space-between; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"c b\" style=\"font-size:13pt\">{{shop_name}}</div>\r\n" +
                "<div class=\"c\" style=\"font-size:8pt\">{{address}}<br>ĐT: {{phone}}</div>\r\n" +
                "<div class=\"line\"></div>\r\n" +
                "<div class=\"c b\" style=\"font-size:11pt\">HÓA ĐƠN BÁN HÀNG</div>\r\n" +
                "<div style=\"font-size:8pt\">Mã đơn: <b>{{order_id}}</b> | {{date}}<br>Khách: {{customer}}</div>\r\n" +
                "<div class=\"line\"></div>\r\n" +
                "<table><thead><tr><th>Món</th><th class=\"c\">SL</th><th class=\"r\">Tiền</th></tr></thead>\r\n" +
                "<tbody>\r\n" +
                "<tr><td>Cà phê sữa đá</td><td class=\"c\">2</td><td class=\"r\">50.000</td></tr>\r\n" +
                "<tr><td>Bánh mì ốp la</td><td class=\"c\">1</td><td class=\"r\">25.000</td></tr>\r\n" +
                "</tbody></table>\r\n" +
                "<div class=\"line\"></div>\r\n" +
                "<div class=\"tot\"><span>TỔNG CỘNG:</span><span>{{total}}</span></div>\r\n" +
                "<div class=\"line\"></div>\r\n" +
                "<div class=\"c\" style=\"font-size:8pt;font-style:italic\">{{note}}</div>\r\n" +
                "</body></html>";
        }

        private static string GetKitchenTicket80mmTemplate()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" +
                "@page { size: 80mm auto; margin: 0; }\r\n" +
                "body { margin: 0; padding: 3mm; width: 72mm; font-family: 'Segoe UI', Arial, sans-serif; color: #000; }\r\n" +
                ".t { font-size: 16pt; font-weight: bold; text-align: center; border: 2px solid #000; padding: 2mm; }\r\n" +
                ".item { font-size: 12pt; font-weight: bold; padding: 2mm 0; border-bottom: 1px dashed #000; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"t\">BÀN {{table}}</div>\r\n" +
                "<div style=\"text-align:center;font-size:8.5pt;margin:1.5mm 0\">{{date}} • #{{order_id}}</div>\r\n" +
                "<div class=\"item\">{{items}}</div>\r\n" +
                "<div style=\"margin-top:2mm;font-size:10pt\"><b>Ghi chú:</b> {{note}}</div>\r\n" +
                "</body></html>";
        }

        private static string GetPriceTag50x30Template()
        {
            return "<!doctype html>\r\n<html><head><meta charset=\"utf-8\">\r\n<style>\r\n" +
                "@page { size: 50mm 30mm; margin: 0; }\r\n" +
                "body { margin: 0; padding: 2mm; width: 50mm; height: 30mm; font-family: 'Segoe UI', Arial, sans-serif; text-align: center; box-sizing: border-box; }\r\n" +
                ".n { font-size: 9pt; font-weight: bold; margin-bottom: 1mm; }\r\n" +
                ".p { font-size: 15pt; font-weight: bold; border: 1.5px solid #000; padding: 1mm 0; margin: 1mm 0; }\r\n" +
                ".s { font-family: Consolas, monospace; font-size: 8pt; }\r\n" +
                "</style></head><body>\r\n" +
                "<div class=\"n\">{{product_name}}</div>\r\n" +
                "<div class=\"p\">{{price}}</div>\r\n" +
                "<div class=\"s\">SKU: {{sku}}</div>\r\n" +
                "</body></html>";
        }
    }
}
