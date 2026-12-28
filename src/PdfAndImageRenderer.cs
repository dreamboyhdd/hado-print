using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace HadoPrint
{
    public static class PdfAndImageRenderer
    {
        public static bool IsPdfExtension(string ext)
        {
            return string.Equals(ext, ".pdf", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsImageExtension(string ext)
        {
            if (string.IsNullOrEmpty(ext)) return false;
            ext = ext.ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" ||
                   ext == ".gif" || ext == ".tif" || ext == ".tiff";
        }

        public static bool IsTextExtension(string ext)
        {
            if (string.IsNullOrEmpty(ext)) return false;
            ext = ext.ToLowerInvariant();
            return ext == ".txt" || ext == ".log" || ext == ".csv";
        }

        private static T AwaitWinRt<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            using (ManualResetEventSlim ev = new ManualResetEventSlim(false))
            {
                op.Completed = delegate(Windows.Foundation.IAsyncOperation<T> info, Windows.Foundation.AsyncStatus status)
                {
                    ev.Set();
                };
                ev.Wait();
                if (op.Status == Windows.Foundation.AsyncStatus.Error)
                {
                    throw op.ErrorCode ?? new Exception("WinRT operation failed.");
                }
                if (op.Status == Windows.Foundation.AsyncStatus.Canceled)
                {
                    throw new OperationCanceledException();
                }
                return op.GetResults();
            }
        }

        private static void AwaitWinRtAction(Windows.Foundation.IAsyncAction op)
        {
            using (ManualResetEventSlim ev = new ManualResetEventSlim(false))
            {
                op.Completed = delegate(Windows.Foundation.IAsyncAction info, Windows.Foundation.AsyncStatus status)
                {
                    ev.Set();
                };
                ev.Wait();
                if (op.Status == Windows.Foundation.AsyncStatus.Error)
                {
                    throw op.ErrorCode ?? new Exception("WinRT action failed.");
                }
                if (op.Status == Windows.Foundation.AsyncStatus.Canceled)
                {
                    throw new OperationCanceledException();
                }
            }
        }

        private static PdfDocument LoadPdfFromPath(string pdfPath)
        {
            byte[] pdfBytes = File.ReadAllBytes(pdfPath);
            using (InMemoryRandomAccessStream stream = new InMemoryRandomAccessStream())
            {
                using (DataWriter writer = new DataWriter(stream))
                {
                    writer.WriteBytes(pdfBytes);
                    AwaitWinRt(writer.StoreAsync());
                    AwaitWinRt(writer.FlushAsync());
                    writer.DetachStream();
                }
                stream.Seek(0);
                return AwaitWinRt(PdfDocument.LoadFromStreamAsync(stream));
            }
        }

        public static int GetPdfPageCount(string pdfPath)
        {
            try
            {
                PdfDocument doc = LoadPdfFromPath(pdfPath);
                return (int)doc.PageCount;
            }
            catch
            {
                return 0;
            }
        }

        public static List<Bitmap> RenderPdfPages(string pdfPath, int targetWidthPx, int pageFrom, int pageTo, CancellationToken cancelToken)
        {
            if (targetWidthPx < 200) targetWidthPx = 576; // 80mm at 203 DPI ~ 576px (printable)
            if (targetWidthPx > 2400) targetWidthPx = 2400;

            List<Bitmap> result = new List<Bitmap>();
            byte[] pdfBytes = File.ReadAllBytes(pdfPath);
            using (InMemoryRandomAccessStream pdfStream = new InMemoryRandomAccessStream())
            {
                using (DataWriter writer = new DataWriter(pdfStream))
                {
                    writer.WriteBytes(pdfBytes);
                    AwaitWinRt(writer.StoreAsync());
                    AwaitWinRt(writer.FlushAsync());
                    writer.DetachStream();
                }
                pdfStream.Seek(0);
                PdfDocument doc = AwaitWinRt(PdfDocument.LoadFromStreamAsync(pdfStream));

                int count = (int)doc.PageCount;
                int start = (pageFrom > 0) ? Math.Max(1, pageFrom) : 1;
                int end = (pageTo > 0) ? Math.Min(count, pageTo) : count;
                if (start > end) { start = 1; end = count; }

                for (int i = start - 1; i < end; i++)
                {
                    cancelToken.ThrowIfCancellationRequested();
                    using (PdfPage page = doc.GetPage((uint)i))
                    {
                        PdfPageRenderOptions opts = new PdfPageRenderOptions();
                        opts.DestinationWidth = (uint)targetWidthPx;
                        opts.BackgroundColor = Windows.UI.Colors.White;

                        using (InMemoryRandomAccessStream stream = new InMemoryRandomAccessStream())
                        {
                            AwaitWinRtAction(page.RenderToStreamAsync(stream, opts));
                            uint size = (uint)stream.Size;
                            byte[] pngBytes = new byte[size];
                            stream.Seek(0);
                            using (DataReader reader = new DataReader(stream))
                            {
                                AwaitWinRt(reader.LoadAsync(size));
                                reader.ReadBytes(pngBytes);
                                reader.DetachStream();
                            }

                            using (MemoryStream ms = new MemoryStream(pngBytes))
                            using (Bitmap tmp = new Bitmap(ms))
                            {
                                Bitmap clone = new Bitmap(tmp.Width, tmp.Height, PixelFormat.Format24bppRgb);
                                using (Graphics g = Graphics.FromImage(clone))
                                {
                                    g.Clear(Color.White);
                                    g.DrawImage(tmp, 0, 0, tmp.Width, tmp.Height);
                                }
                                result.Add(clone);
                            }
                        }
                    }
                }
            }
            return result;
        }

        public static Bitmap LoadImageSafe(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            using (MemoryStream ms = new MemoryStream(bytes))
            using (Image img = Image.FromStream(ms))
            {
                Bitmap bmp = new Bitmap(img.Width, img.Height, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img, 0, 0, img.Width, img.Height);
                }
                return bmp;
            }
        }

        public static Bitmap ApplyRotateAndThermalFilter(Bitmap source, int rotateDegrees, bool convertToMono, bool useDithering, int threshold)
        {
            Bitmap working = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(working))
            {
                g.Clear(Color.White);
                g.DrawImage(source, 0, 0, source.Width, source.Height);
            }

            int rot = ((rotateDegrees % 360) + 360) % 360;
            if (rot == 90) working.RotateFlip(RotateFlipType.Rotate90FlipNone);
            else if (rot == 180) working.RotateFlip(RotateFlipType.Rotate180FlipNone);
            else if (rot == 270) working.RotateFlip(RotateFlipType.Rotate270FlipNone);

            if (!convertToMono) return working;

            if (threshold < 10) threshold = 10;
            if (threshold > 245) threshold = 245;

            ApplyMonochromeInPlace(working, useDithering, threshold);
            return working;
        }

        private static void ApplyMonochromeInPlace(Bitmap bmp, bool dither, int threshold)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            Rectangle rect = new Rectangle(0, 0, w, h);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
            try
            {
                int stride = data.Stride;
                int totalBytes = Math.Abs(stride) * h;
                byte[] buffer = new byte[totalBytes];
                Marshal.Copy(data.Scan0, buffer, 0, totalBytes);

                float[,] lum = null;
                if (dither)
                {
                    lum = new float[h, w];
                    for (int y = 0; y < h; y++)
                    {
                        int row = y * stride;
                        for (int x = 0; x < w; x++)
                        {
                            int idx = row + x * 3;
                            float b = buffer[idx];
                            float g = buffer[idx + 1];
                            float r = buffer[idx + 2];
                            lum[y, x] = 0.299f * r + 0.587f * g + 0.114f * b;
                        }
                    }

                    for (int y = 0; y < h; y++)
                    {
                        int row = y * stride;
                        for (int x = 0; x < w; x++)
                        {
                            float oldVal = lum[y, x];
                            float newVal = (oldVal < threshold) ? 0f : 255f;
                            float err = oldVal - newVal;

                            byte v = (byte)newVal;
                            int idx = row + x * 3;
                            buffer[idx] = v;
                            buffer[idx + 1] = v;
                            buffer[idx + 2] = v;

                            if (x + 1 < w) lum[y, x + 1] += err * 7f / 16f;
                            if (y + 1 < h)
                            {
                                if (x > 0) lum[y + 1, x - 1] += err * 3f / 16f;
                                lum[y + 1, x] += err * 5f / 16f;
                                if (x + 1 < w) lum[y + 1, x + 1] += err * 1f / 16f;
                            }
                        }
                    }
                }
                else
                {
                    for (int y = 0; y < h; y++)
                    {
                        int row = y * stride;
                        for (int x = 0; x < w; x++)
                        {
                            int idx = row + x * 3;
                            int gray = (int)(0.299 * buffer[idx + 2] + 0.587 * buffer[idx + 1] + 0.114 * buffer[idx]);
                            byte v = (gray < threshold) ? (byte)0 : (byte)255;
                            buffer[idx] = v;
                            buffer[idx + 1] = v;
                            buffer[idx + 2] = v;
                        }
                    }
                }

                Marshal.Copy(buffer, 0, data.Scan0, totalBytes);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        public static Bitmap RenderTextToBitmap(string text, PrintOptions opts)
        {
            if (opts == null) opts = new PrintOptions();
            double widthMm = opts.PaperWidthMm > 20 ? opts.PaperWidthMm : 80;
            int dpi = opts.Dpi >= 150 ? opts.Dpi : 203;
            int widthPx = (int)Math.Round((widthMm / 25.4) * dpi);
            int marginPx = (int)Math.Round((Math.Max(1, opts.MarginMm) / 25.4) * dpi);
            int innerW = Math.Max(100, widthPx - marginPx * 2);

            float ptSize = opts.TextFontSize >= 6f ? opts.TextFontSize : 10f;
            FontStyle fs = opts.TextBold ? FontStyle.Bold : FontStyle.Regular;

            StringFormat sf = new StringFormat();
            sf.Trimming = StringTrimming.Word;
            if (string.Equals(opts.TextAlign, "center", StringComparison.OrdinalIgnoreCase)) sf.Alignment = StringAlignment.Center;
            else if (string.Equals(opts.TextAlign, "right", StringComparison.OrdinalIgnoreCase)) sf.Alignment = StringAlignment.Far;
            else sf.Alignment = StringAlignment.Near;

            StringFormat centerSf = new StringFormat();
            centerSf.Alignment = StringAlignment.Center;

            using (Font mainFont = new Font("Consolas", ptSize, fs))
            using (Font headerFont = new Font("Segoe UI", ptSize + 1.5f, FontStyle.Bold))
            using (Font footerFont = new Font("Segoe UI", Math.Max(7f, ptSize - 1.5f), FontStyle.Italic))
            using (Bitmap dummy = new Bitmap(1, 1))
            using (Graphics mg = Graphics.FromImage(dummy))
            {
                mg.PageUnit = GraphicsUnit.Pixel;
                float scale = dpi / 96f;
                using (Font scaledMain = new Font("Segoe UI", ptSize * scale, fs, GraphicsUnit.Pixel))
                using (Font scaledHeader = new Font("Segoe UI", (ptSize + 2f) * scale, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font scaledFooter = new Font("Segoe UI", Math.Max(7f, ptSize - 1f) * scale, FontStyle.Italic, GraphicsUnit.Pixel))
                {
                    float y = marginPx;
                    SizeF headerSize = SizeF.Empty;
                    if (!string.IsNullOrEmpty(opts.HeaderText))
                    {
                        headerSize = mg.MeasureString(opts.HeaderText, scaledHeader, innerW, centerSf);
                        y += headerSize.Height + marginPx * 0.8f;
                    }

                    string body = string.IsNullOrEmpty(text) ? " " : text;
                    SizeF bodySize = mg.MeasureString(body, scaledMain, innerW, sf);
                    y += bodySize.Height + marginPx;

                    SizeF footerSize = SizeF.Empty;
                    if (!string.IsNullOrEmpty(opts.FooterText))
                    {
                        footerSize = mg.MeasureString(opts.FooterText, scaledFooter, innerW, centerSf);
                        y += footerSize.Height + marginPx * 0.8f;
                    }

                    y += marginPx * 2; // bottom feed padding
                    int totalH = Math.Max(80, (int)Math.Ceiling(y));

                    Bitmap bmp = new Bitmap(widthPx, totalH, PixelFormat.Format24bppRgb);
                    bmp.SetResolution(dpi, dpi);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.White);
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        float cy = marginPx;
                        if (!string.IsNullOrEmpty(opts.HeaderText))
                        {
                            g.DrawString(opts.HeaderText, scaledHeader, Brushes.Black, new RectangleF(marginPx, cy, innerW, headerSize.Height + 4), centerSf);
                            cy += headerSize.Height + marginPx * 0.3f;
                            g.DrawLine(new Pen(Color.Black, Math.Max(1f, dpi / 150f)), marginPx, cy, widthPx - marginPx, cy);
                            cy += marginPx * 0.5f;
                        }

                        g.DrawString(body, scaledMain, Brushes.Black, new RectangleF(marginPx, cy, innerW, bodySize.Height + 8), sf);
                        cy += bodySize.Height + marginPx * 0.6f;

                        if (!string.IsNullOrEmpty(opts.FooterText))
                        {
                            g.DrawLine(new Pen(Color.Gray, Math.Max(1f, dpi / 180f)), marginPx, cy, widthPx - marginPx, cy);
                            cy += marginPx * 0.4f;
                            g.DrawString(opts.FooterText, scaledFooter, Brushes.Black, new RectangleF(marginPx, cy, innerW, footerSize.Height + 4), centerSf);
                        }
                    }

                    sf.Dispose();
                    centerSf.Dispose();
                    return bmp;
                }
            }
        }
    }
}
