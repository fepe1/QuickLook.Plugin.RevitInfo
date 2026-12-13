# QuickLook.Plugin.RevitInfo

Plugin para [QuickLook](https://github.com/QL-Win/QuickLook) que muestra la **versión de Revit** y otros datos de archivos `.rvt`, `.rfa`, `.rte` y `.rft` con solo presionar **Espacio** en el Explorador de Windows, **sin abrir Revit**.

**¿Cómo saber la versión de revit de un modelo .rvt sin tener que abrirlo?**

![Vista previa del plugin](docs/captura.png)

## ¿Para qué sirve?

Cuando trabajas con proyectos en distintas versiones de Revit, abrir un archivo con una versión más nueva lo actualiza y, si se guarda, ya no abre en la versión original. Este plugin te dice la versión antes de abrirlo.

## Qué muestra

| Dato | Ejemplo |
|---|---|
| Versión de Revit | Revit 2024 |
| Build | 20230308_1635(x64) |
| Worksharing | No habilitado / Habilitado (archivo central) / Habilitado (copia local) |
| Archivo central | Ruta del modelo central, si aplica |
| Último guardado en | Ruta donde se guardó por última vez |
| Usuario | Usuario de Revit que lo guardó, si aplica |
| Miniatura | Vista previa guardada por Revit |
| Tamaño, fecha, carpeta | Datos del archivo |

## Instalación

1. Instala [QuickLook](https://github.com/QL-Win/QuickLook) y ábrelo.
2. Descarga `QuickLook.Plugin.RevitInfo.qlplugin` desde la sección [Releases](../../releases).
3. Selecciona el archivo `.qlplugin` en el Explorador, presiona **Espacio** y haz clic en **Install**.
4. Reinicia QuickLook.
5. Selecciona cualquier archivo de Revit y presiona **Espacio**.

No necesitas tener Revit instalado.

## Compilar desde el código

Requisitos: Windows, [.NET 8 SDK](https://dotnet.microsoft.com/download) y QuickLook instalado.

```powershell
git clone https://github.com/fepe1/QuickLook.Plugin.RevitInfo.git
cd QuickLook.Plugin.RevitInfo
.\build.ps1
```

`build.ps1` toma `QuickLook.Common.dll` de tu instalación de QuickLook, compila y genera el `.qlplugin`.

## Cómo funciona

Los archivos de Revit son *compound files* OLE (un formato público de Microsoft que funciona como un contenedor con varios bloques internos). El plugin lee la tabla interna del archivo y extrae solo dos bloques:

- `BasicFileInfo`: texto con la versión, el build, el worksharing y las rutas.
- `RevitPreview4.0`: contiene la miniatura en formato PNG.

Como no carga el archivo completo, la vista previa es inmediata aunque el modelo pese cientos de MB. También funciona con archivos abiertos en Revit.

## Licencia

Copyright © 2026 Felipe Pineda

Este programa es software libre: puedes redistribuirlo y/o modificarlo bajo los términos de la
[Licencia Pública General GNU versión 3](LICENSE) (GPL-3.0), publicada por la Free Software Foundation.
Si distribuyes una versión modificada, también debes publicar su código fuente bajo GPL-3.0.

Se distribuye con la esperanza de que sea útil, pero **sin ninguna garantía**.

---

*Este proyecto no está afiliado ni respaldado por Autodesk, Inc. Revit y Autodesk son marcas registradas de Autodesk, Inc.*
