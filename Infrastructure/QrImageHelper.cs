using QRCoder;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace NSDL_Protean_DNF.Infrastructure
{
    /// <summary>
    /// Produces pincode QR PNGs at a fixed physical size of 1.76 cm × 1.76 cm
    /// (208 × 208 pixels at 300 DPI) and stores them next to the running EXE.
    ///
    /// Why a fixed pixel/DPI size: Crystal Reports image fields can stretch QR code
    /// bitmaps inconsistently across sections. Embedding identical pixel dimensions
    /// AND DPI metadata in every PNG makes the QR's natural printed size the same
    /// regardless of the field size in the .rpt layout, so the field's sizing in
    /// Crystal does not influence whether the QR remains scannable.
    /// </summary>
    internal static class QrImageHelper
    {
        // Physical target: 1.76 cm × 1.76 cm.
        // 1.76 / 2.54 ≈ 0.69291 inch.  At 300 DPI that is 207.87 px → round to 208 px.
        // Actual physical width: 208 / 300 × 2.54 ≈ 1.7611 cm (within 0.0011 cm of target).
        public const int TargetPixels = 208;
        public const float TargetDpi = 300f;

        // QRCoder produces a Version-1 21×21 module matrix for short pincodes plus a
        // 4-module quiet zone on each side (29 modules total).  Rendering at 20 px per
        // module gives a 580 px source bitmap that downsamples cleanly with NearestNeighbor
        // to 208 px without blurring the module edges.
        private const int SourcePixelsPerModule = 20;

        /// <summary>
        /// Folder where QR PNGs are stored.  Lives next to the running EXE so that the
        /// generated artifacts ship with whichever build is being executed.
        /// </summary>
        public static string QrFolder
        {
            get
            {
                var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "QR Codes");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        /// <summary>
        /// Returns the canonical absolute path for a pincode's QR PNG (creates the folder
        /// if it does not yet exist).
        /// </summary>
        public static string GetQrImagePath(string pincode)
        {
            return Path.Combine(QrFolder, $"{pincode}.png");
        }

        /// <summary>
        /// Encodes <paramref name="text"/> as a QR code and writes a PNG of exactly
        /// <see cref="TargetPixels"/> × <see cref="TargetPixels"/> pixels at
        /// <see cref="TargetDpi"/> DPI to <paramref name="filePath"/>.
        /// </summary>
        public static void SaveQrPng(string text, string filePath)
        {
            using var qrGenerator = new QRCodeGenerator();
            using var qrData = qrGenerator.CreateQrCode(text ?? string.Empty, QRCodeGenerator.ECCLevel.Q);
            using var qrCode = new QRCode(qrData);
            using var rendered = qrCode.GetGraphic(SourcePixelsPerModule);

            using var output = new Bitmap(TargetPixels, TargetPixels, PixelFormat.Format32bppArgb);
            output.SetResolution(TargetDpi, TargetDpi);

            using (var g = Graphics.FromImage(output))
            {
                // NearestNeighbor preserves crisp module edges; any smoothing/bicubic mode
                // would blur the QR and degrade scannability.
                g.PageUnit = GraphicsUnit.Pixel;
                g.SmoothingMode = SmoothingMode.None;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.CompositingQuality = CompositingQuality.HighSpeed;
                g.Clear(Color.White);
                g.DrawImage(
                    rendered,
                    new Rectangle(0, 0, TargetPixels, TargetPixels),
                    new Rectangle(0, 0, rendered.Width, rendered.Height),
                    GraphicsUnit.Pixel);
            }

            // Atomic write: produce the PNG on a sibling temp path then rename, so
            // concurrent generators never observe a half-written file.
            var tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            output.Save(tempPath, ImageFormat.Png);

            try
            {
                if (File.Exists(filePath))
                    File.Delete(filePath);
                File.Move(tempPath, filePath);
            }
            catch
            {
                // If the rename loses a race, fall back to a copy + best-effort cleanup.
                if (File.Exists(tempPath) && !File.Exists(filePath))
                {
                    try { File.Copy(tempPath, filePath, overwrite: true); } catch { /* ignore */ }
                }
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* ignore */ }
            }
        }
    }
}
