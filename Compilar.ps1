# Compila NoticiasTech.exe y su instalador (Instalador-NoticiasTech-vX.Y.exe) con el csc de
# .NET Framework (solo C# 5). La version sale de AssemblyFileVersion en NoticiasTech.cs.
# Uso:  powershell -ExecutionPolicy Bypass -File Compilar.ps1
#       ... -Salida ruta\prueba.exe   compila solo la app en otra ruta (sin instalador)
param([string]$Salida)

$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$soloApp = [bool]$Salida
if (-not $Salida) { $Salida = Join-Path $aqui 'NoticiasTech.exe' }
$fuente = Join-Path $aqui 'NoticiasTech.cs'
$ico = Join-Path $aqui 'NoticiasTech.ico'

$refs = '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
        '/r:System.Xml.dll', '/r:System.Web.Extensions.dll',
        # WPF: solo para decodificar WebP con los codecs de imagen de Windows
        "/r:$(Split-Path $csc)\WPF\PresentationCore.dll", "/r:$(Split-Path $csc)\WPF\WindowsBase.dll", '/r:System.Xaml.dll', '/r:System.Security.dll'
$base = @('/nologo', '/target:winexe', '/optimize+', '/codepage:65001', '/platform:anycpu') + $refs

# El icono lo dibuja la propia app: se compila una vez sin icono para generarlo.
if (-not (Test-Path $ico)) {
    $tmp = Join-Path $env:TEMP 'NoticiasTech-icono.exe'
    & $csc @base "/out:$tmp" $fuente
    if ($LASTEXITCODE -ne 0) { throw 'Error de compilacion' }
    Start-Process -FilePath $tmp -ArgumentList '/icono', "`"$ico`"" -Wait
    Remove-Item $tmp -Force -ErrorAction SilentlyContinue
}

for ($i = 1; $i -le 5; $i++) {
    & $csc @base "/win32icon:$ico" "/out:$Salida" $fuente
    if ($LASTEXITCODE -eq 0) { break }
    if ($i -eq 5) { throw 'Error de compilacion (si la app esta abierta, cierrela desde la bandeja y repita)' }
    Start-Sleep -Seconds 2   # OneDrive o la app abierta pueden bloquear el .exe unos segundos
}
$v = (Get-Item $Salida).VersionInfo.FileVersion
Write-Host "Compilado: $Salida (v$v, $([math]::Round((Get-Item $Salida).Length/1KB)) KB)"
if ($soloApp) { return }

# ---- Instalador: lleva dentro el exe recien compilado y se nombra con la version
Get-ChildItem $aqui -Filter 'Instalador-NoticiasTech-v*.exe' | Remove-Item -Force
$inst = Join-Path $aqui "Instalador-NoticiasTech-v$v.exe"
$verCs = Join-Path $env:TEMP 'NoticiasTech-VersionInstalador.cs'
Set-Content $verCs -Encoding UTF8 -Value @(
    "[assembly: System.Reflection.AssemblyFileVersion(`"$v`")]",
    '[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]',
    "namespace NoticiasTechInstalador { static class Ver { public const string V = `"$v`"; } }")
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /platform:anycpu /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    "/win32icon:$ico" "/resource:$Salida,NoticiasTech.exe" "/out:$inst" (Join-Path $aqui 'Instalador.cs') $verCs
if ($LASTEXITCODE -ne 0) { throw 'Error al compilar el instalador' }
Remove-Item $verCs -Force -ErrorAction SilentlyContinue
Write-Host "Instalador: $inst ($([math]::Round((Get-Item $inst).Length/1KB)) KB)"
