// Plugin.cs
// Punto de entrada: QuickLook busca clases que implementen IViewer dentro de
// los archivos QuickLook.Plugin.*.dll y les pregunta si pueden abrir cada archivo.

using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using QuickLook.Common.Plugin;

namespace QuickLook.Plugin.RevitInfo
{
    public class Plugin : IViewer
    {
        private static readonly HashSet<string> Extensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".rvt", ".rfa", ".rte", ".rft" };

        private RevitInfoPanel _panel;

        // Prioridad mayor que los visores genericos de QuickLook (que usan 0 o menos)
        public int Priority => 10;

        public void Init()
        {
        }

        public bool CanHandle(string path)
        {
            return !Directory.Exists(path) && Extensions.Contains(Path.GetExtension(path));
        }

        public void Prepare(string path, ContextObject context)
        {
            context.PreferredSize = new Size(760, 430);
        }

        public void View(string path, ContextObject context)
        {
            context.IsBusy = true;

            RevitFileInfo info = RevitFileInfo.Load(path);
            _panel = new RevitInfoPanel(path, info);

            context.ViewerContent = _panel;
            context.Title = info.Version != null
                ? Path.GetFileName(path) + "   |   Revit " + info.Version
                : Path.GetFileName(path);

            context.IsBusy = false;
        }

        public void Cleanup()
        {
            _panel = null;
        }
    }
}
