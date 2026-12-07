# Publica una version nueva de Noticias Tech en GitHub.
# Antes: subir el numero en  [assembly: AssemblyFileVersion("X.Y")]  de NoticiasTech.cs,
#        anotar los cambios en CAMBIOS.md y cerrar la app (tambien desde la bandeja).
# Uso:   powershell -ExecutionPolicy Bypass -File Publicar.ps1 -Mensaje "que cambio"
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

$dest = Join-Path $aqui 'versiones\windows'
New-Item -ItemType Directory -Force $dest | Out-Null
$exe = Join-Path $dest "NoticiasTech-$tag.exe"
Copy-Item (Join-Path $aqui 'NoticiasTech.exe') $exe -Force
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLower()
Set-Content (Join-Path $dest 'ultima-version.txt') -Encoding ASCII -Value @("version=$ver", "file=NoticiasTech-$tag.exe", "sha256=$hash")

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
Write-Host "Publicado $tag ($local) y verificado en GitHub."
