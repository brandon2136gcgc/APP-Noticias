# Publica una version nueva de Noticias Tech en GitHub: Windows y Android SIEMPRE con el mismo numero.
# Antes: subir el numero en  [assembly: AssemblyFileVersion("X.Y")]  de NoticiasTech.cs (unico lugar),
#        anotar los cambios en CAMBIOS.md y cerrar la app (tambien desde la bandeja).
# Uso:   powershell -ExecutionPolicy Bypass -File Publicar.ps1 -Mensaje "que cambio"
#
# Que hace: compila la app y el instalador, los copia a versiones\windows con la version en el nombre,
# pone esa misma version en la app Android (android\app\build.gradle), crea el commit y la etiqueta y
# los sube. Al llegar a GitHub, Actions compila y firma el APK y lo deja en versiones\android
# (3-5 minutos despues; hacer luego  git pull --rebase origin main).
param([Parameter(Mandatory = $true)][string]$Mensaje)

$ErrorActionPreference = 'Stop'
$aqui = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $aqui

$fuente = Get-Content (Join-Path $aqui 'NoticiasTech.cs') -Raw -Encoding UTF8
if ($fuente -notmatch 'AssemblyFileVersion\("(\d+\.\d+)"\)') { throw 'No se encontro la version en NoticiasTech.cs' }
$ver = $Matches[1]
$tag = "v$ver"
if (git tag --list $tag) { throw "La version $tag ya esta publicada. Suba el numero en NoticiasTech.cs." }

& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $aqui 'Compilar.ps1')
if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar' }

# ---- Windows: exe portable + instalador, con la version en el nombre
$dest = Join-Path $aqui 'versiones\windows'
New-Item -ItemType Directory -Force $dest | Out-Null
# Solo se guarda la ultima version: la nueva reemplaza a la anterior (las viejas siguen en el historial de git)
Get-ChildItem $dest -Filter '*NoticiasTech-v*.exe' | Remove-Item -Force
$exe = Join-Path $dest "NoticiasTech-$tag.exe"
$inst = Join-Path $dest "Instalador-NoticiasTech-$tag.exe"
Copy-Item (Join-Path $aqui 'NoticiasTech.exe') $exe -Force
Copy-Item (Join-Path $aqui "Instalador-NoticiasTech-$tag.exe") $inst -Force
$h1 = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLower()
$h2 = (Get-FileHash $inst -Algorithm SHA256).Hash.ToLower()
Set-Content (Join-Path $dest 'ultima-version.txt') -Encoding ASCII -Value @(
    "version=$ver", "instalador=Instalador-NoticiasTech-$tag.exe", "sha256_instalador=$h2",
    "file=NoticiasTech-$tag.exe", "sha256=$h1")

# ---- Android: misma version; versionCode sube de uno en uno (Android lo exige para actualizar)
$gradle = Join-Path $aqui 'android\app\build.gradle'
$g = [IO.File]::ReadAllText($gradle)
if ($g -notmatch 'versionCode (\d+)') { throw 'No se encontro versionCode en build.gradle' }
$code = [int]$Matches[1] + 1
$g = $g -replace 'versionCode \d+', "versionCode $code"
$g = $g -replace "versionName '[^']*'", "versionName '$ver'"
[IO.File]::WriteAllText($gradle, $g, (New-Object Text.UTF8Encoding $false))

# Las instrucciones nativas de git escriben avisos por stderr: no tratarlos como error
$ErrorActionPreference = 'Continue'
git add -A
git commit -m "$tag - $Mensaje" -m "Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>"
if ($LASTEXITCODE -ne 0) { throw 'No se pudo crear el commit' }
git tag -a $tag -m "$tag - $Mensaje"
git push origin main
git push origin $tag

# Comprobar que de verdad llego al remoto
git fetch origin --tags
$local = git rev-parse HEAD
$remoto = git rev-parse origin/main
if ($local -ne $remoto) { throw "El push NO llego: local $local, remoto $remoto. Ejecute: git push origin main" }
Write-Host "Publicado $tag ($local) y verificado en GitHub. El APK $tag lo compila GitHub en unos minutos."
