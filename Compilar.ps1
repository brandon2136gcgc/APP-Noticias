# Compila NoticiasTech.exe con el csc de .NET Framework (solo C# 5).
# Uso:  powershell -ExecutionPolicy Bypass -File Compilar.ps1  [-Salida ruta\NoticiasTech.exe]
param([string]$Salida)

$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not $Salida) { $Salida = Join-Path $aqui 'NoticiasTech.exe' }
$fuente = Join-Path $aqui 'NoticiasTech.cs'
$ico = Join-Path $aqui 'NoticiasTech.ico'

$refs = '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
        '/r:System.Xml.dll', '/r:System.Web.Extensions.dll'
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
