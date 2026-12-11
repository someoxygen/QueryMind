. "$PSScriptRoot/env.ps1"
node scripts/local-db.cjs
if($LASTEXITCODE){throw 'Database startup failed'}
. "$PSScriptRoot/env.ps1"
$api=Start-Process dotnet -ArgumentList @('run','--project','src/QueryMind.Api','--no-launch-profile','--urls','http://127.0.0.1:5080') -WindowStyle Hidden -PassThru
Write-Host 'QueryMind http://127.0.0.1:5173 | API http://127.0.0.1:5080'
try {npm.cmd run dev --prefix frontend} finally {if(!$api.HasExited){Stop-Process -Id $api.Id}}
