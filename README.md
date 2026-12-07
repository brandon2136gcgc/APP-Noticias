# Noticias Tech

Lector de noticias de tecnología: reúne los titulares de más de 100 fuentes (celulares, piezas de PC, IA, software, videojuegos, juegos gratis de Steam, Epic Games y similares, seguridad) en una sola ventana, las clasifica por tema y traduce al español las que vienen en inglés.

## Descargar

| Plataforma | Dónde |
|---|---|
| Windows | carpeta [`versiones/windows`](versiones/windows) — descargar el `NoticiasTech-vX.Y.exe` más reciente y abrirlo (no necesita instalación) |
| Android | carpeta `versiones/android` — en preparación |

El historial de cambios está en [CAMBIOS.md](CAMBIOS.md). Cada versión publicada tiene además su etiqueta (`v1.1`, `v1.2`…).

## Estructura

| Ruta | Contenido |
|---|---|
| `NoticiasTech.cs` | Todo el código de la app de Windows (C# 5 / WinForms, .NET Framework 4) |
| `Compilar.ps1` | Compila `NoticiasTech.exe` con el `csc` que trae Windows |
| `Publicar.ps1` | Compila, guarda el exe en `versiones/windows`, etiqueta la versión y la sube a GitHub |
| `versiones/windows` | Ejecutables publicados y `ultima-version.txt` (versión, archivo y SHA-256) |
| `versiones/android` | APK publicados (cuando exista la versión de Android) |

## Publicar una versión

1. Subir el número en `[assembly: AssemblyFileVersion("X.Y")]` (inicio de `NoticiasTech.cs`).
2. Anotar los cambios en `CAMBIOS.md`.
3. Cerrar la app (también desde la bandeja) y ejecutar:

```powershell
powershell -ExecutionPolicy Bypass -File Publicar.ps1 -Mensaje "qué cambió"
```

## Datos y privacidad

La app solo lee RSS públicos y guarda sus datos en `%LOCALAPPDATA%\NoticiasTech`. Para traducir envía los titulares en inglés al traductor web gratuito de Google (servicio no oficial; si deja de responder, las noticias quedan en inglés).
