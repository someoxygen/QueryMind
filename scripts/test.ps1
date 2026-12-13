$ErrorActionPreference='Stop'
# Runs the same checks as .github/workflows/ci.yml against the local databases. Run it before pushing a branch.
# The API (5080) and Vite (5173) are started for the HTTP and browser suites when they are not already running, and stopped afterwards.
. "$PSScriptRoot/env.ps1"
function Assert-Exit([string]$operation){if($LASTEXITCODE){throw "$operation failed ($LASTEXITCODE)"}}
function Test-Url([string]$url){try{Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 2|Out-Null;$true}catch{$false}}
dotnet test -c Release
Assert-Exit 'Backend suite'
npm.cmd run lint --prefix frontend
Assert-Exit 'Frontend lint'
npm.cmd run build --prefix frontend
Assert-Exit 'TypeScript and Vite build'
$started=@()
try {
 if(-not (Test-Url 'http://127.0.0.1:5080/health')){
  $started+=Start-Process dotnet -ArgumentList @('run','-c','Release','--no-build','--project','src/QueryMind.Api','--no-launch-profile','--urls','http://127.0.0.1:5080') -WindowStyle Hidden -PassThru
  foreach($i in 1..60){if(Test-Url 'http://127.0.0.1:5080/health'){break};Start-Sleep 1}
  if(-not (Test-Url 'http://127.0.0.1:5080/health')){throw 'API did not start on 5080'}
 }
 if(-not (Test-Url 'http://127.0.0.1:5173/')){
  $started+=Start-Process npm.cmd -ArgumentList @('run','dev','--prefix','frontend') -WindowStyle Hidden -PassThru
  foreach($i in 1..30){if(Test-Url 'http://127.0.0.1:5173/'){break};Start-Sleep 1}
 }
 Push-Location frontend
 try {
  npx.cmd vitest run src
  Assert-Exit 'Frontend unit tests'
  npx.cmd playwright install chromium
  Assert-Exit 'Browser installation'
  npx.cmd playwright test e2e --reporter=line
  Assert-Exit 'Browser suite'
  npm.cmd audit --omit=dev --audit-level=high
  Assert-Exit 'Frontend dependency audit'
 } finally {Pop-Location}
 if(-not (Test-Path .local/node_modules/pg)){npm.cmd install --prefix .local pg@8;Assert-Exit 'pg install'}
 foreach($script in @('permissions.cjs','evaluate.cjs','smoke.mjs','mcp-smoke.mjs','scan.mjs')){
  node "scripts/$script"
  Assert-Exit $script
 }
} finally {
 # npm starts Vite as a child process, so the whole tree is stopped.
 foreach($p in $started){if(-not $p.HasExited){taskkill /PID $p.Id /T /F|Out-Null}}
}
Write-Host 'All CI checks passed locally.'
