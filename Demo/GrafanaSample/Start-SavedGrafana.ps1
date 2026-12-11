$ErrorActionPreference = 'Stop'
$workspace = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$demo = Join-Path $workspace '.codex_tmp/grafana-local'
$grafana = Get-ChildItem -LiteralPath $demo -Directory -Filter 'grafana-*' |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'bin/grafana.exe') } |
    Select-Object -First 1
if (!$grafana) { throw "The portable Grafana binary is missing from $demo" }

& node (Join-Path $PSScriptRoot 'build_saved_dashboard.mjs') $demo
if ($LASTEXITCODE -ne 0) { throw 'Could not prepare the saved sample dashboard' }
$env:GF_PATHS_PROVISIONING = Join-Path $demo 'provisioning'
$env:GF_PATHS_DATA = Join-Path $demo 'data'
New-Item -ItemType Directory -Path $env:GF_PATHS_DATA -Force | Out-Null
$env:GF_SERVER_HTTP_ADDR = '127.0.0.1'
$env:GF_SERVER_HTTP_PORT = '44258'
$env:GF_SERVER_ROOT_URL = 'http://127.0.0.1:44258/'
$env:GF_AUTH_ANONYMOUS_ENABLED = 'true'
$env:GF_AUTH_ANONYMOUS_ORG_ROLE = 'Viewer'
$env:GF_AUTH_DISABLE_LOGIN_FORM = 'true'
$env:GF_AUTH_BASIC_ENABLED = 'false'
$env:GF_ANALYTICS_REPORTING_ENABLED = 'false'
$env:GF_ANALYTICS_CHECK_FOR_UPDATES = 'false'
$env:GF_ANALYTICS_CHECK_FOR_PLUGIN_UPDATES = 'false'
$env:GF_PLUGINS_PREINSTALL_DISABLED = 'true'
$env:GF_LOG_LEVEL = 'warn'
Write-Host 'Grafana sample dashboard will be at http://127.0.0.1:44258/d/arimms-saved-nodes/ar-imms-saved-node-samples'
& (Join-Path $grafana.FullName 'bin/grafana.exe') server --homepath $grafana.FullName
exit $LASTEXITCODE
