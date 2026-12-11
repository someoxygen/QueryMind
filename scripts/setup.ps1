. "$PSScriptRoot/seed.ps1"
. "$PSScriptRoot/env.ps1"
if(!(Test-Path .env)){Copy-Item .env.example .env}
foreach($argsList in @(@('tool','restore'),@('restore'),@('tool','run','dotnet-ef','database','update','--project','src/QueryMind.Api'))){
 & dotnet @argsList
 if($LASTEXITCODE){throw 'Backend setup failed'}
}
. "$PSScriptRoot/vector.ps1"
npm.cmd ci --prefix frontend
if($LASTEXITCODE){throw 'Frontend setup failed'}

