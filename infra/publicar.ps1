# Compila la web y la API, y publica en el App Service. Se corre cada vez que hay cambios.
#
#   ./infra/publicar.ps1 -Sufijo usb01
#   ./infra/publicar.ps1 -Sufijo usb01 -Sembrar     # además crea los usuarios de prueba en la base de Azure
param(
    [Parameter(Mandatory)] [string] $Sufijo,
    [string] $Grupo = "rg-etiqueta",
    [switch] $Sembrar
)
$ErrorActionPreference = "Stop"
$raiz = Split-Path $PSScriptRoot -Parent
$app = "etiqueta-$Sufijo"
$servidor = "pg-etiqueta-$Sufijo"
$salida = Join-Path $raiz "publicar"
$zip = Join-Path $raiz "publicar.zip"

function Paso($texto) { Write-Host "`n== $texto" -ForegroundColor Yellow }
function Exigir($accion) { if ($LASTEXITCODE -ne 0) { throw "Falló: $accion" } }

Paso "Pruebas"
dotnet test (Join-Path $raiz "EtiquetaCalidad.slnx") --nologo -v q; Exigir "pruebas"

Paso "Web"
Push-Location (Join-Path $raiz "web"); npm ci --no-audit --no-fund; Exigir "npm ci"; npm run build; Exigir "npm run build"; Pop-Location

Paso "API"
Remove-Item $salida, $zip -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish (Join-Path $raiz "src/Etiqueta.Api") -c Release -o $salida --nologo; Exigir "dotnet publish"
Compress-Archive -Path (Join-Path $salida "*") -DestinationPath $zip

Paso "Despliegue en $app"
az webapp deploy -g $Grupo -n $app --src-path $zip --type zip -o none; Exigir "az webapp deploy"

if ($Sembrar) {
    Paso "Usuarios de prueba en la base de Azure"
    $ip = (Invoke-RestMethod "https://api.ipify.org")
    az postgres flexible-server firewall-rule create -g $Grupo -n $servidor --rule-name pc-desarrollo `
        --start-ip-address $ip --end-ip-address $ip -o none; Exigir "regla de firewall"
    $upn = az ad signed-in-user show --query userPrincipalName -o tsv
    $env:ConnectionStrings__Etiqueta = "Host=$servidor.postgres.database.azure.com;Database=etiqueta;Username=$upn;Ssl Mode=Require"
    $env:Base__EntraId = "true"
    dotnet run --project (Join-Path $raiz "src/Etiqueta.Sembrador"); Exigir "sembrador"
    Remove-Item Env:ConnectionStrings__Etiqueta, Env:Base__EntraId
    az postgres flexible-server firewall-rule delete -g $Grupo -n $servidor --rule-name pc-desarrollo --yes -o none
}

Paso "Salud"
Start-Sleep -Seconds 20
Invoke-RestMethod "https://$app.azurewebsites.net/salud"
Write-Host "`nhttps://$app.azurewebsites.net" -ForegroundColor Green
