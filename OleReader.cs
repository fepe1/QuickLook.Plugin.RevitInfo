// OleReader.cs
// Lector minimo de archivos OLE / Compound File (el formato interno de .rvt y .rfa).
// Lee SOLO los streams pedidos, sin cargar el archivo completo en memoria.
// Es el mismo algoritmo del script Version-Revit.ps1, pasado a C#.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace QuickLook.Plugin.RevitInfo
{
    internal static class OleReader
    {
        private const uint MaxReg = 0xFFFFFFFA; // valores >= a este no son sectores validos
        private const int MaxStreamSize = 64 * 1024 * 1024;
        private static readonly byte[] Signature = { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 };

        /// <summary>
        /// Devuelve un diccionario nombre -> bytes con los streams encontrados.
        /// Lanza InvalidDataException si el archivo no es OLE.
        /// </summary>
        public static Dictionary<string, byte[]> ReadStreams(string path, params string[] names)
        {
            var result = new Dictionary<string, byte[]>();
            var wanted = new HashSet<string>(names, StringComparer.Ordinal);

            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                           FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] h = ReadAt(fs, 0, 512);
                if (h.Length < 512) throw new InvalidDataException("Archivo demasiado pequeno");
                for (int i = 0; i < Signature.Length; i++)
                    if (h[i] != Signature[i]) throw new InvalidDataException("No es un archivo OLE");

                int secSize = 1 << BitConverter.ToUInt16(h, 0x1E);
                int miniSize = 1 << BitConverter.ToUInt16(h, 0x20);
                uint dirStart = BitConverter.ToUInt32(h, 0x30);
                uint cutoff = BitConverter.ToUInt32(h, 0x38);
                uint miniFatStart = BitConverter.ToUInt32(h, 0x3C);
                uint difatStart = BitConverter.ToUInt32(h, 0x44);
                uint numDifat = BitConverter.ToUInt32(h, 0x48);

                // 1) Sectores que forman la FAT: 109 en la cabecera + cadena DIFAT
                var fatSectors = new List<uint>();
                for (int i = 0; i < 109; i++)
                {
                    uint v = BitConverter.ToUInt32(h, 0x4C + 4 * i);
                    if (v < MaxReg) fatSectors.Add(v);
                }
                int perDifat = secSize / 4 - 1;
                uint d = difatStart;
                for (uint k = 0; d < MaxReg && k < numDifat; k++)
                {
                    byte[] b = ReadSector(fs, d, secSize);
                    for (int j = 0; j < perDifat; j++)
                    {
                        uint v = BitConverter.ToUInt32(b, 4 * j);
                        if (v < MaxReg) fatSectors.Add(v);
                    }
                    d = BitConverter.ToUInt32(b, 4 * perDifat);
                }

                // 2) Tabla FAT completa
                var fat = new uint[fatSectors.Count * secSize / 4];
                for (int i = 0; i < fatSectors.Count; i++)
                {
                    byte[] b = ReadSector(fs, fatSectors[i], secSize);
                    Buffer.BlockCopy(b, 0, fat, i * secSize, b.Length);
                }

                // 3) Directorio: raiz (mini stream) + streams pedidos
                uint rootStart = MaxReg;
                bool rootFound = false;
                var targets = new Dictionary<string, KeyValuePair<uint, uint>>(); // nombre -> (inicio, tamano)
                foreach (uint sec in GetChain(fat, dirStart))
                {
                    byte[] b = ReadSector(fs, sec, secSize);
                    for (int off = 0; off + 128 <= b.Length; off += 128)
                    {
                        int len = BitConverter.ToUInt16(b, off + 0x40);
                        if (len < 2 || len > 64) continue;
                        string name = Encoding.Unicode.GetString(b, off, len - 2);
                        byte type = b[off + 0x42];
                        uint start = BitConverter.ToUInt32(b, off + 0x74);
                        uint size = BitConverter.ToUInt32(b, off + 0x78);
                        if (type == 5 && !rootFound) { rootStart = start; rootFound = true; }
                        if (type == 2 && wanted.Contains(name) && !targets.ContainsKey(name))
                            targets[name] = new KeyValuePair<uint, uint>(start, size);
                    }
                    if (rootFound && targets.Count == wanted.Count) break;
                }

                // 4) Leer cada stream
                uint[] miniFat = null;
                List<uint> rootChain = null;
                foreach (var t in targets)
                {
                    uint start = t.Value.Key;
                    int size = (int)Math.Min(t.Value.Value, (uint)MaxStreamSize);
                    var data = new byte[size];
                    int pos = 0;

                    if (t.Value.Value < cutoff)
                    {
                        // Stream pequeno: vive dentro del "mini stream" de la raiz
                        if (miniFat == null)
                        {
                            var ms = new MemoryStream();
                            foreach (uint sec in GetChain(fat, miniFatStart))
                            {
                                byte[] b = ReadSector(fs, sec, secSize);
                                ms.Write(b, 0, b.Length);
                            }
                            byte[] mfBytes = ms.ToArray();
                            miniFat = new uint[mfBytes.Length / 4];
                            Buffer.BlockCopy(mfBytes, 0, miniFat, 0, miniFat.Length * 4);
                            rootChain = GetChain(fat, rootStart);
                        }
                        foreach (uint m in GetChain(miniFat, start))
                        {
                            long offMini = (long)m * miniSize;
                            int idx = (int)(offMini / secSize);
                            if (idx >= rootChain.Count) break;
                            long fileOff = ((long)rootChain[idx] + 1) * secSize + offMini % secSize;
                            int n = Math.Min(miniSize, size - pos);
                            byte[] b = ReadAt(fs, fileOff, n);
                            Array.Copy(b, 0, data, pos, b.Length);
                            pos += n;
                            if (pos >= size) break;
                        }
                    }
                    else
                    {
                        // Stream grande: cadena de sectores normales
                        foreach (uint sec in GetChain(fat, start))
                        {
                            int n = Math.Min(secSize, size - pos);
                            byte[] b = ReadAt(fs, ((long)sec + 1) * secSize, n);
                            Array.Copy(b, 0, data, pos, b.Length);
                            pos += n;
                            if (pos >= size) break;
                        }
                    }
                    result[t.Key] = data;
                }
            }
            return result;
        }

        private static List<uint> GetChain(uint[] table, uint start)
        {
            var list = new List<uint>();
            uint s = start;
            while (s < MaxReg && s < table.Length && list.Count <= table.Length)
            {
                list.Add(s);
                s = table[s];
            }
            return list;
        }

        private static byte[] ReadSector(FileStream fs, uint sector, int secSize)
        {
            return ReadAt(fs, ((long)sector + 1) * secSize, secSize);
        }

        private static byte[] ReadAt(FileStream fs, long offset, int count)
        {
            var buf = new byte[count];
            fs.Seek(offset, SeekOrigin.Begin);
            int n = 0;
            while (n < count)
            {
                int r = fs.Read(buf, n, count - n);
                if (r <= 0) break;
                n += r;
            }
            if (n < count) Array.Resize(ref buf, n);
            return buf;
        }
    }
}
