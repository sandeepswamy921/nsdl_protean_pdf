using PdfSharp.Fonts;
using System;
using System.Collections.Generic;
using System.IO;

namespace NSDL_Protean_DNF.Infrastructure
{
    internal static class PdfSharpFontBootstrapper
    {
        public static void Ensure()
        {
            if (GlobalFontSettings.FontResolver == null)
            {
                GlobalFontSettings.FontResolver = new WindowsFontResolver();
            }
        }
    }

    internal sealed class WindowsFontResolver : IFontResolver
    {
        private const string SegoeUiFamily = "Segoe UI";
        private const string ArialFamily = "Arial";
        private static readonly string FontsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

        private static readonly Dictionary<string, string> FaceNameToFile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "SegoeUI#Regular", "segoeui.ttf" },
            { "SegoeUI#Bold", "segoeuib.ttf" },
            { "SegoeUI#Italic", "segoeuii.ttf" },
            { "SegoeUI#BoldItalic", "segoeuiz.ttf" },
            { "Arial#Regular", "arial.ttf" },
            { "Arial#Bold", "arialbd.ttf" },
            { "Arial#Italic", "ariali.ttf" },
            { "Arial#BoldItalic", "arialbi.ttf" },
        };

        private static readonly Dictionary<string, byte[]> FontDataCache = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly object CacheLock = new object();

        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic)
        {
            if (string.IsNullOrWhiteSpace(familyName))
                return null;

            if (IsMatch(familyName, SegoeUiFamily))
            {
                var faceName = PickFaceName("SegoeUI", bold, italic)
                    ?? PickFaceName("Arial", bold, italic);
                return faceName == null ? null : new FontResolverInfo(faceName);
            }

            if (IsMatch(familyName, ArialFamily))
            {
                var faceName = PickFaceName("Arial", bold, italic);
                return faceName == null ? null : new FontResolverInfo(faceName);
            }

            return null;
        }

        public byte[] GetFont(string faceName)
        {
            if (string.IsNullOrWhiteSpace(faceName))
                return null;

            lock (CacheLock)
            {
                if (FontDataCache.TryGetValue(faceName, out var cached))
                    return cached;
            }

            if (!FaceNameToFile.TryGetValue(faceName, out var fileName))
                return null;

            var path = Path.Combine(FontsFolder, fileName);
            if (!File.Exists(path))
                return null;

            var data = File.ReadAllBytes(path);
            lock (CacheLock)
            {
                if (!FontDataCache.ContainsKey(faceName))
                    FontDataCache[faceName] = data;
            }

            return data;
        }

        private static bool IsMatch(string value, string expected)
        {
            if (value.Equals(expected, StringComparison.OrdinalIgnoreCase))
                return true;

            var compactValue = value.Replace(" ", string.Empty);
            var compactExpected = expected.Replace(" ", string.Empty);
            return compactValue.Equals(compactExpected, StringComparison.OrdinalIgnoreCase);
        }

        private static string PickFaceName(string familyKey, bool bold, bool italic)
        {
            string[] candidates =
            {
                bold && italic ? familyKey + "#BoldItalic" : null,
                bold ? familyKey + "#Bold" : null,
                italic ? familyKey + "#Italic" : null,
                familyKey + "#Regular"
            };

            foreach (var candidate in candidates)
            {
                if (string.IsNullOrEmpty(candidate))
                    continue;

                if (FaceNameToFile.TryGetValue(candidate, out var fileName) &&
                    !string.IsNullOrWhiteSpace(fileName) &&
                    File.Exists(Path.Combine(FontsFolder, fileName)))
                    return candidate;
            }

            return null;
        }
    }
}
