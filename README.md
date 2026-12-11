# Noticias Tech

Lector de noticias de tecnología: reúne los titulares de más de 100 fuentes (celulares, piezas de PC, IA, software, videojuegos, juegos gratis de Steam, Epic Games y similares, seguridad) en una sola ventana, las clasifica por tema y traduce al español las que vienen en inglés.

## Descargar

| Plataforma | Dónde |
|---|---|
| Windows | carpeta [`versiones/windows`](versiones/windows) — descargar el `Instalador-NoticiasTech-vX.Y.exe` más reciente y ejecutarlo (no pide administrador). También está el `NoticiasTech-vX.Y.exe` suelto, que funciona sin instalar |
| Android | carpeta [`versiones/android`](versiones/android) — descargar el `NoticiasTech-vX.Y.apk` más reciente en el celular y abrirlo (Android pedirá permiso para instalar apps de esta fuente) |

El historial de cambios está en [CAMBIOS.md](CAMBIOS.md). Cada versión publicada tiene además su etiqueta (`v1.1`, `v1.2`…).

## Estructura

| Ruta | Contenido |
|---|---|
| `NoticiasTech.cs` | Todo el código de la app de Windows (C# 5 / WinForms, .NET Framework 4) |
| `Instalador.cs` | Código del instalador de Windows (lleva dentro `NoticiasTech.exe`) |
| `Compilar.ps1` | Compila `NoticiasTech.exe` y `Instalador-NoticiasTech-vX.Y.exe` con el `csc` que trae Windows |
| `Publicar.ps1` | Compila, guarda exe e instalador en `versiones/windows`, pone la misma versión en Android, etiqueta y sube a GitHub |
| `versiones/windows` | Ejecutable e instalador de la última versión (cada versión reemplaza a la anterior) y `ultima-version.txt` (versión, archivo y SHA-256) |
| `android/` | Proyecto de la app Android (Kotlin). Se compila en GitHub Actions, no en el PC |
| `versiones/android` | APK de la última versión (reemplaza al anterior) y `ultima-version.txt` |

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
- No se publica por separado: `Publicar.ps1` le pone la misma versión que a Windows y, al subir, GitHub Actions compila, firma y deja el APK en `versiones/android` (3-5 minutos).
- La firma usa `android/firma/noticias-tech.p12`, cifrada con la contraseña guardada en el secreto `ANDROID_KEYSTORE_PASSWORD` del repositorio. Si se pierde esa contraseña no se podrán publicar actualizaciones instalables sobre la app ya instalada (habría que desinstalar y volver a instalar).
- Windows y Android llevan siempre el mismo número de versión; se cambia en un solo lugar (`AssemblyFileVersion` en `NoticiasTech.cs`).

## Instalador de Windows

- Instala en `%LOCALAPPDATA%\Programs\NoticiasTech` para el usuario actual; no necesita administrador.
- Sin ventanas (para instalar en varios equipos): `Instalador-NoticiasTech-vX.Y.exe /silencioso` — opciones `/sinescritorio` (sin acceso directo en el escritorio) e `/inicio` (iniciar con Windows).
- Desinstalar: desde "Aplicaciones instaladas" de Windows, o `NoticiasTech.exe /desinstalar` (con `/silencioso` no pregunta y conserva noticias y ajustes).

## Actualización automática (desde la v1.6)
Las dos apps leen `versiones/<plataforma>/ultima-version.txt` de este repositorio, descargan el archivo que indica, comprueban su SHA-256 y se actualizan solas.
- **Windows**: al abrir y cada 3 horas. El `.exe` nuevo se aplica cuando la ventana está oculta en la bandeja o al cerrar la app. No se aplica a la copia que está junto a `NoticiasTech.cs` (la de desarrollo).
- **Android**: al abrir la app y con la actualización en segundo plano. Android solo acepta el APK si está firmado con la misma llave. La primera actualización pide una confirmación; desde Android 12 las siguientes son silenciosas.
- En ambas: menú → "Buscar actualización de la app" para no esperar.
