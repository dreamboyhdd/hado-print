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
            return ApplyRotateAndThermalFilter(source, rotateDegrees, false, convertToMono, useDithering, threshold);
        }

        public static Bitmap ApplyRotateAndThermalFilter(Bitmap source, int rotateDegrees, bool grayscaleOnly, bool convertToMono, bool useDithering, int threshold)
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

            if (grayscaleOnly && !convertToMono)
            {
                ApplyGrayscaleInPlace(working);
                return working;
            }

            if (!convertToMono) return working;

            if (threshold < 10) threshold = 10;
            if (threshold > 245) threshold = 245;

            ApplyMonochromeInPlace(working, useDithering, threshold);
            return working;
        }

        private static void ApplyGrayscaleInPlace(Bitmap bmp)
        {
            Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
            try
            {
                int stride = data.Stride;
                int totalBytes = Math.Abs(stride) * bmp.Height;
                byte[] buffer = new byte[totalBytes];
                Marshal.Copy(data.Scan0, buffer, 0, totalBytes);
                for (int y = 0; y < bmp.Height; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        int idx = row + x * 3;
                        byte gray = (byte)(0.299 * buffer[idx + 2] + 0.587 * buffer[idx + 1] + 0.114 * buffer[idx]);
                        buffer[idx] = gray;
                        buffer[idx + 1] = gray;
                        buffer[idx + 2] = gray;
                    }
                }
                Marshal.Copy(buffer, 0, data.Scan0, totalBytes);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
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

        public static Bitmap TrimWhiteMargins(Bitmap src, int whiteThreshold, int padPx)
        {
            if (src == null) return null;
            int w = src.Width;
            int h = src.Height;
            int minX = w, minY = h, maxX = -1, maxY = -1;

            BitmapData data = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = data.Stride;
                byte[] buf = new byte[Math.Abs(stride) * h];
                Marshal.Copy(data.Scan0, buf, 0, buf.Length);
                for (int y = 0; y < h; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        int idx = row + x * 3;
                        int lum = (int)(0.299 * buf[idx + 2] + 0.587 * buf[idx + 1] + 0.114 * buf[idx]);
                        if (lum < whiteThreshold)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }
            }
            finally
            {
                src.UnlockBits(data);
            }

            if (maxX < minX || maxY < minY)
            {
                return new Bitmap(src);
            }

            int x0 = Math.Max(0, minX - padPx);
            int y0 = Math.Max(0, minY - padPx);
            int x1 = Math.Min(w - 1, maxX + padPx);
            int y1 = Math.Min(h - 1, maxY + padPx);
            int cw = Math.Max(1, x1 - x0 + 1);
            int ch = Math.Max(1, y1 - y0 + 1);

            Bitmap cropped = new Bitmap(cw, ch, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(cropped))
            {
                g.Clear(Color.White);
                g.DrawImage(src, new Rectangle(0, 0, cw, ch), new Rectangle(x0, y0, cw, ch), GraphicsUnit.Pixel);
            }
            return cropped;
        }

        public static long CountDarkPixels(Bitmap bmp, int luminanceCutoff)
        {
            if (bmp == null) return 0;
            long count = 0;
            Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            BitmapData data = null;
            try
            {
                data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                int stride = data.Stride;
                int bytes = Math.Abs(stride) * bmp.Height;
                byte[] buf = new byte[bytes];
                Marshal.Copy(data.Scan0, buf, 0, bytes);
                for (int y = 0; y < bmp.Height; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        int idx = row + x * 3;
                        int gray = (int)(0.299 * buf[idx + 2] + 0.587 * buf[idx + 1] + 0.114 * buf[idx]);
                        if (gray < luminanceCutoff) count++;
                    }
                }
            }
            catch { }
            finally
            {
                if (data != null) bmp.UnlockBits(data);
            }
            return count;
        }

        public static byte[] BuildEscPosRasterJob(List<Bitmap> pages, double paperWidthMm, bool autoCut, int feedLines, int threshold, bool useDithering)
        {
            // Standard exact hardware printable dot widths at 203 DPI (8 dots/mm):
            // 80mm thermal head (XP-80C / POS-80) -> EXACTLY 576 dots (72.0 mm, 72 bytes/row)
            // 58mm thermal head -> EXACTLY 384 dots (48.0 mm, 48 bytes/row)
            int targetWidthDots;
            if (paperWidthMm <= 62) targetWidthDots = 384;
            else if (paperWidthMm >= 68 && paperWidthMm <= 86) targetWidthDots = 576;
            else targetWidthDots = Math.Max(192, Math.Min(832, (int)Math.Round(((paperWidthMm - 8) / 25.4) * 203.0)));
            // Align width strictly to multiple of 8
            targetWidthDots = (targetWidthDots / 8) * 8;
            if (targetWidthDots < 64) targetWidthDots = 384;
            int widthBytes = targetWidthDots / 8;

            // Higher threshold (185) preserves thin Vietnamese strokes, barcodes & QR codes crisply
            if (threshold < 40 || threshold > 235) threshold = 185;
            if (feedLines < 0) feedLines = 0;
            if (feedLines > 10) feedLines = 10;

            using (MemoryStream ms = new MemoryStream())
            {
                // ESC @ : Initialize printer
                ms.WriteByte(0x1B);
                ms.WriteByte(0x40);
                // ESC a 0 : Left justification (clears any leftover center/right offset)
                ms.WriteByte(0x1B);
                ms.WriteByte(0x61);
                ms.WriteByte(0x00);
                // GS L 0 0 : Set left margin to 0 (prevents horizontal shift & right-edge wraparound!)
                ms.WriteByte(0x1D);
                ms.WriteByte(0x4C);
                ms.WriteByte(0x00);
                ms.WriteByte(0x00);
                // GS W nL nH : Set exact print area width in dots
                ms.WriteByte(0x1D);
                ms.WriteByte(0x57);
                ms.WriteByte((byte)(targetWidthDots & 0xFF));
                ms.WriteByte((byte)((targetWidthDots >> 8) & 0xFF));

                for (int p = 0; p < pages.Count; p++)
                {
                    Bitmap srcRaw = pages[p];
                    if (srcRaw == null) continue;
                    // Auto-trim dead outer white margins so labels & HTML templates fill the full 72mm head symmetrically!
                    using (Bitmap src = TrimWhiteMargins(srcRaw, 238, 2))
                    {
                    // Render slightly inset (8px left+right safety margin) so borders never clip on XP-80C
                    const int sidePad = 8;
                    int drawW = Math.Max(64, targetWidthDots - sidePad * 2);
                    int targetH = Math.Max(1, (int)Math.Round((double)src.Height * drawW / Math.Max(1, src.Width)));

                    using (Bitmap resized = new Bitmap(targetWidthDots, targetH, PixelFormat.Format24bppRgb))
                    {
                        using (Graphics g = Graphics.FromImage(resized))
                        {
                            g.Clear(Color.White);
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(src, sidePad, 0, drawW, targetH);
                        }

                        if (useDithering)
                        {
                            ApplyMonochromeInPlace(resized, true, threshold);
                        }

                        Rectangle rect = new Rectangle(0, 0, targetWidthDots, targetH);
                        BitmapData data = resized.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                        try
                        {
                            int stride = data.Stride;
                            byte[] rgb = new byte[Math.Abs(stride) * targetH];
                            Marshal.Copy(data.Scan0, rgb, 0, rgb.Length);

                            // Band height 128 rows keeps XP-80C USB buffer fast and overflow-free
                            const int bandRows = 128;
                            for (int yStart = 0; yStart < targetH; yStart += bandRows)
                            {
                                int h = Math.Min(bandRows, targetH - yStart);
                                // GS v 0 m xL xH yL yH
                                ms.WriteByte(0x1D);
                                ms.WriteByte(0x76);
                                ms.WriteByte(0x30);
                                ms.WriteByte(0x00); // normal 1x1
                                ms.WriteByte((byte)(widthBytes & 0xFF));
                                ms.WriteByte((byte)((widthBytes >> 8) & 0xFF));
                                ms.WriteByte((byte)(h & 0xFF));
                                ms.WriteByte((byte)((h >> 8) & 0xFF));

                                for (int rowOffset = 0; rowOffset < h; rowOffset++)
                                {
                                    int y = yStart + rowOffset;
                                    int rowBase = y * stride;
                                    for (int bx = 0; bx < widthBytes; bx++)
                                    {
                                        byte packed = 0;
                                        int pxBase = bx * 8;
                                        for (int bit = 0; bit < 8; bit++)
                                        {
                                            int idx = rowBase + (pxBase + bit) * 3;
                                            int gray = (int)(0.299 * rgb[idx + 2] + 0.587 * rgb[idx + 1] + 0.114 * rgb[idx]);
                                            if (gray < threshold)
                                            {
                                                packed |= (byte)(1 << (7 - bit));
                                            }
                                        }
                                        ms.WriteByte(packed);
                                    }
                                }
                            }
                        }
                        finally
                        {
                            resized.UnlockBits(data);
                        }
                    }
                    }

                    if (p < pages.Count - 1)
                    {
                        if (feedLines > 0) { ms.WriteByte(0x1B); ms.WriteByte(0x64); ms.WriteByte((byte)feedLines); }
                    }
                }

                // Feed only requested lines past print head (0 = tightest possible top/bottom margin!)
                if (feedLines > 0)
                {
                    ms.WriteByte(0x1B);
                    ms.WriteByte(0x64);
                    ms.WriteByte((byte)feedLines);
                }

                if (autoCut)
                {
                    // SINGLE partial cut (GS V 66 0) in the SAME RAW job!
                    ms.WriteByte(0x1D);
                    ms.WriteByte(0x56);
                    ms.WriteByte(0x42);
                    ms.WriteByte(0x00);
                }

                return ms.ToArray();
            }
        }
    }
}
