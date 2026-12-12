$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$archive=Join-Path (Resolve-Path .local) 'vector.zip'
if(!(Test-Path $archive)){Invoke-WebRequest -UseBasicParsing 'https://github.com/andreiramani/pgvector_pgsql_windows/releases/download/0.8.6_17/vector.v0.8.6-pg17.zip' -OutFile $archive}
if((Get-FileHash $archive -Algorithm SHA256).Hash -ne '420388e9e9f05d92f06d6967ce8772483629b27a66ca9255925fa0fdd445438e'){throw 'pgvector archive digest mismatch'}
$native=(Resolve-Path '.local/node_modules/@embedded-postgres/windows-x64/native').Path
if(!(Test-Path (Join-Path $native 'lib/vector.dll'))){tar -xf $archive -C $native lib/vector.dll share/extension
if($LASTEXITCODE){throw 'pgvector extraction failed'}}
node scripts/vector-schema.cjs
if($LASTEXITCODE){throw 'pgvector initialization failed'}
