using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NSDL_Protean_DNF.Infrastructure
{
    internal sealed class PdfReportWriter : IDisposable
    {
        private const double Margin = 40;
        private const double LineHeight = 16;
        private const double SectionSpacing = 10;

        private readonly PdfDocument _document;
        private PdfPage _page;
        private XGraphics _graphics;
        private double _cursorY;

        private readonly XFont _titleFont;
        private readonly XFont _subtitleFont;
        private readonly XFont _sectionFont;
        private readonly XFont _bodyFont;
        private double PageWidth => _page.Width.Point;
        private double PageHeight => _page.Height.Point;

        public PdfReportWriter()
        {
            PdfSharpFontBootstrapper.Ensure();

            _titleFont = new XFont("Segoe UI", 18, XFontStyleEx.Bold);
            _subtitleFont = new XFont("Segoe UI", 11, XFontStyleEx.Regular);
            _sectionFont = new XFont("Segoe UI", 12, XFontStyleEx.Bold);
            _bodyFont = new XFont("Segoe UI", 10, XFontStyleEx.Regular);

            _document = new PdfDocument();
            AddPage();
        }

        public void AddTitle(string title, string subtitle = null)
        {
            if (string.IsNullOrWhiteSpace(title))
                return;

            EnsureSpace(28);
            _graphics.DrawString(title, _titleFont, XBrushes.Black, new XRect(Margin, _cursorY, PageWidth - (Margin * 2), 24), XStringFormats.TopLeft);
            _cursorY += 26;

            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                foreach (var line in Wrap(subtitle, _subtitleFont, PageWidth - (Margin * 2)))
                {
                    EnsureSpace(LineHeight);
                    _graphics.DrawString(line, _subtitleFont, XBrushes.Gray, new XRect(Margin, _cursorY, PageWidth - (Margin * 2), LineHeight), XStringFormats.TopLeft);
                    _cursorY += LineHeight;
                }
            }

            _cursorY += SectionSpacing;
        }

        public void AddSection(string header, IEnumerable<KeyValuePair<string, string>> rows)
        {
            if (!string.IsNullOrWhiteSpace(header))
            {
                EnsureSpace(22);
                _graphics.DrawString(header, _sectionFont, XBrushes.Black, new XRect(Margin, _cursorY, PageWidth - (Margin * 2), 18), XStringFormats.TopLeft);
                _cursorY += 20;
            }

            if (rows == null)
                return;

            var keyWidth = 220;
            var gap = 10;
            var valueWidth = PageWidth - (Margin * 2) - keyWidth - gap;

            foreach (var row in rows)
            {
                var keyText = row.Key ?? string.Empty;
                var valueText = row.Value ?? string.Empty;

                var wrappedValue = Wrap(valueText, _bodyFont, valueWidth).ToList();
                if (wrappedValue.Count == 0)
                    wrappedValue.Add(string.Empty);

                for (var i = 0; i < wrappedValue.Count; i++)
                {
                    EnsureSpace(LineHeight);
                    if (i == 0)
                    {
                        _graphics.DrawString(keyText, _bodyFont, XBrushes.Black, new XRect(Margin, _cursorY, keyWidth, LineHeight), XStringFormats.TopLeft);
                    }

                    _graphics.DrawString(wrappedValue[i], _bodyFont, XBrushes.Black, new XRect(Margin + keyWidth + gap, _cursorY, valueWidth, LineHeight), XStringFormats.TopLeft);
                    _cursorY += LineHeight;
                }
            }

            _cursorY += SectionSpacing;
        }

        public void AddBullets(string header, IEnumerable<string> bullets)
        {
            if (!string.IsNullOrWhiteSpace(header))
            {
                EnsureSpace(22);
                _graphics.DrawString(header, _sectionFont, XBrushes.Black, new XRect(Margin, _cursorY, PageWidth - (Margin * 2), 18), XStringFormats.TopLeft);
                _cursorY += 20;
            }

            if (bullets == null)
                return;

            var bulletWidth = PageWidth - (Margin * 2) - 12;
            foreach (var bullet in bullets)
            {
                foreach (var line in Wrap(bullet ?? string.Empty, _bodyFont, bulletWidth))
                {
                    EnsureSpace(LineHeight);
                    _graphics.DrawString("- " + line, _bodyFont, XBrushes.Black, new XRect(Margin, _cursorY, PageWidth - (Margin * 2), LineHeight), XStringFormats.TopLeft);
                    _cursorY += LineHeight;
                }
            }

            _cursorY += SectionSpacing;
        }

        public void Save(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Output path is required.", nameof(path));

            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(folder))
                Directory.CreateDirectory(folder);

            _document.Save(path);
        }

        public void Dispose()
        {
            _graphics?.Dispose();
            _document?.Close();
        }

        private void AddPage()
        {
            _page = _document.AddPage();
            _page.Size = PageSize.A4;
            _graphics?.Dispose();
            _graphics = XGraphics.FromPdfPage(_page);
            _cursorY = Margin;
        }

        private void EnsureSpace(double height)
        {
            if (_cursorY + height <= PageHeight - Margin)
                return;

            AddPage();
        }

        private IEnumerable<string> Wrap(string text, XFont font, double maxWidth)
        {
            if (string.IsNullOrWhiteSpace(text))
                return new[] { string.Empty };

            var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var lines = new List<string>();
            var current = string.Empty;

            foreach (var word in words)
            {
                var test = string.IsNullOrEmpty(current) ? word : current + " " + word;
                var size = _graphics.MeasureString(test, font);

                if (size.Width > maxWidth && !string.IsNullOrEmpty(current))
                {
                    lines.Add(current);
                    current = word;
                }
                else
                {
                    current = test;
                }
            }

            if (!string.IsNullOrEmpty(current))
                lines.Add(current);

            return lines;
        }
    }
}
