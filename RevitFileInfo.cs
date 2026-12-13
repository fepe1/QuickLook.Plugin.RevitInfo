// RevitFileInfo.cs
// Extrae version, build, worksharing, rutas y miniatura de un archivo de Revit.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace QuickLook.Plugin.RevitInfo
{
    internal class RevitFileInfo
    {
        public string Version;        // "2024"
        public string Build;          // "20230308_1635(x64)"
        public string Worksharing;    // traducido al espanol
        public string CentralPath;
        public string LastSavePath;
        public string Username;
        public byte[] PreviewPng;     // PNG de la miniatura (o null)
        public string Error;

        private static readonly string[] VersionPatterns =
        {
            @"Format:\s*(20\d{2})",
            @"Autodesk Revit(?: [A-Za-z]+)? (20\d{2})"
        };

        public static RevitFileInfo Load(string path)
        {
            var info = new RevitFileInfo();
            Dictionary<string, byte[]> streams;
            try
            {
                streams = OleReader.ReadStreams(path, "BasicFileInfo", "RevitPreview4.0");
            }
            catch (InvalidDataException)
            {
                info.Error = "No es un archivo de Revit valido.";
                return info;
            }
            catch (IOException ex)
            {
                info.Error = "No se pudo leer el archivo: " + ex.Message;
                return info;
            }
            catch (UnauthorizedAccessException ex)
            {
                info.Error = "Sin permiso para leer el archivo: " + ex.Message;
                return info;
            }

            byte[] basic;
            if (streams.TryGetValue("BasicFileInfo", out basic))
                info.ParseBasicFileInfo(basic);
            else
                info.Error = "El archivo no contiene BasicFileInfo.";

            byte[] preview;
            if (streams.TryGetValue("RevitPreview4.0", out preview))
                info.PreviewPng = ExtractPng(preview);

            return info;
        }

        private void ParseBasicFileInfo(byte[] data)
        {
            if (data.Length < 4) return;

            // BasicFileInfo mezcla datos binarios con texto UTF-16: se prueban varias lecturas
            var texts = new[]
            {
                Encoding.Unicode.GetString(data, 0, data.Length),
                Encoding.Unicode.GetString(data, 1, data.Length - 1),
                Encoding.BigEndianUnicode.GetString(data, 0, data.Length)
            };

            string text = null;
            foreach (string p in VersionPatterns)
            {
                foreach (string t in texts)
                {
                    Match m = Regex.Match(t, p);
                    if (m.Success) { Version = m.Groups[1].Value; text = t; break; }
                }
                if (text != null) break;
            }
            if (text == null) return;

            Build = Field(text, @"Build:\s*(\d{8}_\d{4}(?:\(x64\))?)");
            Worksharing = TranslateWorksharing(Field(text, @"Worksharing:[ \t]*([^\r\n\0]*)"));
            CentralPath = Field(text, @"Central Model Path:[ \t]*([^\r\n\0]*)");
            LastSavePath = Field(text, @"Last Save Path:[ \t]*([^\r\n\0]*)");
            Username = Field(text, @"Username:[ \t]*([^\r\n\0]*)");
        }

        private static string Field(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern);
            if (!m.Success) return null;
            string v = Regex.Replace(m.Groups[1].Value, @"[\x00-\x1F�]", "").Trim();
            return v.Length == 0 ? null : v;
        }

        private static string TranslateWorksharing(string v)
        {
            if (v == null) return null;
            string l = v.ToLowerInvariant();
            if (l.Contains("not enabled")) return "No habilitado";
            if (l.Contains("central")) return "Habilitado (archivo central)";
            if (l.Contains("local")) return "Habilitado (copia local)";
            return v;
        }

        // La miniatura es un PNG guardado dentro del stream, despues de una cabecera propia
        private static byte[] ExtractPng(byte[] data)
        {
            byte[] sig = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            int start = IndexOf(data, sig, 0);
            if (start < 0) return null;
            byte[] iend = { 0x49, 0x45, 0x4E, 0x44 }; // "IEND"
            int e = IndexOf(data, iend, start);
            int end = e < 0 ? data.Length : Math.Min(data.Length, e + 8); // IEND + CRC
            var png = new byte[end - start];
            Array.Copy(data, start, png, 0, png.Length);
            return png;
        }

        private static int IndexOf(byte[] data, byte[] pattern, int from)
        {
            for (int i = from; i <= data.Length - pattern.Length; i++)
            {
                int j = 0;
                while (j < pattern.Length && data[i + j] == pattern[j]) j++;
                if (j == pattern.Length) return i;
            }
            return -1;
        }
    }
}
