$ErrorActionPreference='Stop'
. "$PSScriptRoot/env.ps1"
function Assert-Exit([string]$operation){if($LASTEXITCODE){throw "$operation failed ($LASTEXITCODE)"}}
dotnet test -c Release
Assert-Exit 'Backend suite'
npm.cmd run lint --prefix frontend
Assert-Exit 'Frontend lint'
npm.cmd run build --prefix frontend
Assert-Exit 'TypeScript and Vite build'
Push-Location frontend
try {
 npx.cmd vitest run src
 Assert-Exit 'Frontend unit tests'
 npx.cmd playwright install chromium
 Assert-Exit 'Browser installation'
 npx.cmd playwright test e2e --reporter=line
 Assert-Exit 'Browser suite'
 npm.cmd audit --audit-level=high
 Assert-Exit 'Frontend dependency audit'
} finally {Pop-Location}
foreach($script in @('permissions.cjs','evaluate.cjs','smoke.mjs','mcp-smoke.mjs','scan.mjs')){
 node "scripts/$script"
 Assert-Exit $script
}
