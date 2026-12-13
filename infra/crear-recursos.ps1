# Crea en Azure todo lo que necesita la etiqueta digital. Se corre una sola vez por ambiente.
# Requiere Azure CLI con la sesión abierta (az login). No usa contraseñas: PostgreSQL acepta solo
# Microsoft Entra ID, y la API entra con la identidad administrada del App Service.
#
#   ./infra/crear-recursos.ps1 -Sufijo usb01 -Region eastus2
#
# Piloto: App Service B1 Linux + PostgreSQL Flexible B1ms (unos USD 30 al mes).
# En la planta se cambian los SKU y se agrega red privada; el resto del script no cambia.
param(
    [Parameter(Mandatory)] [string] $Sufijo,
    [string] $Region = "eastus2",
    [string] $Grupo = "rg-etiqueta",
    [string] $Runtime = "DOTNETCORE:10.0",
    [string] $SkuApp = "B1",
    [string] $SkuBase = "Standard_B1ms"
)
$ErrorActionPreference = "Stop"
$az = "az"
$app = "etiqueta-$Sufijo"
$plan = "plan-etiqueta-$Sufijo"
$servidor = "pg-etiqueta-$Sufijo"
$base = "etiqueta"

function Paso($texto) { Write-Host "`n== $texto" -ForegroundColor Yellow }
function Az { & $az @args; if ($LASTEXITCODE -ne 0) { throw "Falló: az $args" } }

Paso "Usuario que administra"
$usuario = Az ad signed-in-user show --query "{upn:userPrincipalName, id:id}" -o json | ConvertFrom-Json
Write-Host "$($usuario.upn)"

Paso "Grupo de recursos $Grupo en $Region"
Az group create -n $Grupo -l $Region -o none

Paso "PostgreSQL $servidor (solo Microsoft Entra ID)"
Az postgres flexible-server create -g $Grupo -n $servidor -l $Region `
    --tier Burstable --sku-name $SkuBase --storage-size 32 --version 17 `
    --microsoft-entra-auth Enabled --password-auth Disabled `
    --admin-display-name $usuario.upn --admin-object-id $usuario.id --admin-type User `
    --public-access 0.0.0.0 --backup-retention 7 --yes -o none
Az postgres flexible-server db create -g $Grupo -s $servidor -d $base -o none

Paso "App Service $app ($SkuApp, Linux, $Runtime)"
Az appservice plan create -g $Grupo -n $plan -l $Region --is-linux --sku $SkuApp -o none
Az webapp create -g $Grupo -p $plan -n $app --runtime $Runtime -o none
Az webapp config set -g $Grupo -n $app --always-on true --web-sockets-enabled true --http20-enabled true `
    --min-tls-version 1.2 --ftps-state Disabled --generic-configurations '{\"healthCheckPath\": \"/salud\"}' -o none
Az webapp update -g $Grupo -n $app --https-only true -o none

Paso "Identidad administrada de la API como administradora de la base"
$identidad = Az webapp identity assign -g $Grupo -n $app --query principalId -o tsv
Az postgres flexible-server microsoft-entra-admin create -g $Grupo -s $servidor `
    --display-name $app --object-id $identidad --type ServicePrincipal -o none

Paso "Configuración de la API"
$cadena = "Host=$servidor.postgres.database.azure.com;Database=$base;Username=$app;Ssl Mode=Require"
Az webapp config appsettings set -g $Grupo -n $app -o none --settings `
    ASPNETCORE_ENVIRONMENT=Production `
    "ConnectionStrings__Etiqueta=$cadena" `
    Base__EntraId=true `
    Base__MigrarAlArrancar=true `
    WEBSITE_TIME_ZONE=America/Bogota

Write-Host "`nListo: https://$app.azurewebsites.net" -ForegroundColor Green
Write-Host "Siguiente paso: ./infra/publicar.ps1 -Sufijo $Sufijo"
