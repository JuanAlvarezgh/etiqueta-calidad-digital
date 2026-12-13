# Publica la API con la web (wwwroot) y la carpeta de descargas (APK) en Azure App Service.
# La web tiene que estar compilada antes (npm run build en web\, que escribe en src\Etiqueta.Api\wwwroot).
#
#   powershell -ExecutionPolicy Bypass -File infra\publicar-azure.ps1
param(
    [string] $Grupo = 'rg-etiqueta',
    [string] $App = 'etiqueta-calidad'
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$salida = Join-Path $env:TEMP "etiqueta-publicar-$(Get-Date -Format 'yyyyMMddHHmmss')"

dotnet publish (Join-Path $raiz 'src\Etiqueta.Api') -c Release -o $salida --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Falló dotnet publish.' }

# El APK no lo copia dotnet publish: se agrega a mano junto a version.json.
$descargas = Join-Path $salida 'descargas'
New-Item -ItemType Directory -Force $descargas | Out-Null
Copy-Item (Join-Path $raiz 'src\Etiqueta.Api\descargas\*') $descargas -Force

$zip = "$salida.zip"
# tar (de Windows) y no Compress-Archive: el de Windows PowerShell guarda las rutas con «\» y App Service
# (Linux) rechaza el paquete.
tar -a -c -f $zip -C $salida *
if ($LASTEXITCODE -ne 0) { throw 'Falló el empaquetado.' }
Write-Host ("Paquete de {0:N1} MB" -f ((Get-Item $zip).Length / 1MB))
az webapp deploy -g $Grupo -n $App --src-path $zip --type zip --restart true -o none
if ($LASTEXITCODE -ne 0) { throw 'Falló la publicación en Azure.' }
Write-Host "Listo: https://$App.azurewebsites.net"
