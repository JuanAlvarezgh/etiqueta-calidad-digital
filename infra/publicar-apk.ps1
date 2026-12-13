# Compila la web y la app de Android y las publica en /descargar, con su versión.
# La app instalada compara su versión con la publicada (/api/version) y avisa que hay una nueva.
#
#   & .\infra\publicar-apk.ps1                          (servidor https://etiqueta.example.com)
#   & .\infra\publicar-apk.ps1 -Servidor https://otro    (otro servidor, por ejemplo uno de pruebas)
param([string] $Servidor = 'https://etiqueta.example.com')
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$web = Join-Path $raiz 'web'

# Versión = fecha y hora de la compilación. Se compara como texto («20261021.1430» > «20261020.0900»).
$ahora = Get-Date
$version = $ahora.ToString('yyyyMMdd.HHmm')
# Código de versión de Android: minutos desde 2026, siempre creciente, para que se instale encima.
$codigo = [int](($ahora - [datetime]'2026-01-01').TotalMinutes)

Write-Host "== Web $version para $Servidor"
$env:VITE_SERVIDOR = $Servidor
$env:VITE_VERSION_APP = $version
Push-Location $web
try {
    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación de la web.' }
    npx cap sync android
    if ($LASTEXITCODE -ne 0) { throw 'Falló cap sync.' }

    Write-Host "== APK (código $codigo)"
    $env:JAVA_HOME = 'C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot'
    $env:ANDROID_HOME = Join-Path $env:LOCALAPPDATA 'Android\Sdk'
    Push-Location (Join-Path $web 'android')
    try {
        .\gradlew.bat assembleDebug -q "-PcodigoVersion=$codigo" "-PnombreVersion=$version"
        if ($LASTEXITCODE -ne 0) { throw 'Falló Gradle.' }
    } finally { Pop-Location }
} finally { Pop-Location }

$descargas = Join-Path $raiz 'src\Etiqueta.Api\descargas'
New-Item -ItemType Directory -Force $descargas | Out-Null
Copy-Item (Join-Path $web 'android\app\build\outputs\apk\debug\app-debug.apk') (Join-Path $descargas 'etiqueta-calidad.apk') -Force
@{ version = $version; codigo = $codigo; fecha = $ahora.ToString('o') } | ConvertTo-Json | Set-Content (Join-Path $descargas 'version.json') -Encoding utf8
Write-Host "Listo: versión $version publicada en $Servidor/descargar"
