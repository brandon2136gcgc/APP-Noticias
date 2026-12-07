# Noticias Tech

Lector de noticias de tecnología: reúne los titulares de más de 100 fuentes (celulares, piezas de PC, IA, software, videojuegos, juegos gratis de Steam, Epic Games y similares, seguridad) en una sola ventana, las clasifica por tema y traduce al español las que vienen en inglés.

## Descargar

| Plataforma | Dónde |
|---|---|
| Windows | carpeta [`versiones/windows`](versiones/windows) — descargar el `NoticiasTech-vX.Y.exe` más reciente y abrirlo (no necesita instalación) |
| Android | carpeta [`versiones/android`](versiones/android) — descargar el `NoticiasTech-vX.Y.apk` más reciente en el celular y abrirlo (Android pedirá permiso para instalar apps de esta fuente) |

El historial de cambios está en [CAMBIOS.md](CAMBIOS.md). Cada versión publicada tiene además su etiqueta (`v1.1`, `v1.2`…).

## Estructura

| Ruta | Contenido |
|---|---|
| `NoticiasTech.cs` | Todo el código de la app de Windows (C# 5 / WinForms, .NET Framework 4) |
| `Compilar.ps1` | Compila `NoticiasTech.exe` con el `csc` que trae Windows |
| `Publicar.ps1` | Compila, guarda el exe en `versiones/windows`, etiqueta la versión y la sube a GitHub |
| `versiones/windows` | Ejecutables publicados y `ultima-version.txt` (versión, archivo y SHA-256) |
| `android/` | Proyecto de la app Android (Kotlin). Se compila en GitHub Actions, no en el PC |
| `versiones/android` | APK publicados y `ultima-version.txt` |

## Publicar una versión

1. Subir el número en `[assembly: AssemblyFileVersion("X.Y")]` (inicio de `NoticiasTech.cs`).
2. Anotar los cambios en `CAMBIOS.md`.
3. Cerrar la app (también desde la bandeja) y ejecutar:

```powershell
powershell -ExecutionPolicy Bypass -File Publicar.ps1 -Mensaje "qué cambió"
```

## Datos y privacidad

La app solo lee RSS públicos y guarda sus datos en `%LOCALAPPDATA%\NoticiasTech`. Para traducir envía los titulares en inglés al traductor web gratuito de Google (servicio no oficial; si deja de responder, las noticias quedan en inglés).

## Android

- El código está en `android/`. La lista de fuentes (`Sources.kt`) y el clasificador deben mantenerse iguales a los de `NoticiasTech.cs`.
- Para publicar: subir `versionName` y `versionCode` en `android/app/build.gradle`, anotar en `CAMBIOS.md` y hacer `git push`. GitHub Actions compila, firma y deja el APK en `versiones/android` (3-5 minutos).
- La firma usa `android/firma/noticias-tech.p12`, cifrada con la contraseña guardada en el secreto `ANDROID_KEYSTORE_PASSWORD` del repositorio. Si se pierde esa contraseña no se podrán publicar actualizaciones instalables sobre la app ya instalada (habría que desinstalar y volver a instalar).
- El número de versión es uno solo para todo el repositorio: cada publicación (de Windows, de Android o de ambas) toma el siguiente.
