$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
foreach ($envFile in @('.local/db.env','.env')) {
 if(Test-Path $envFile){foreach($line in Get-Content $envFile){if($line -cmatch '^([A-Z][A-Z_0-9]*)=(.+)$'){[Environment]::SetEnvironmentVariable($matches[1],$matches[2],'Process')}}}
}

