$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
npm.cmd install --prefix .local @embedded-postgres/windows-x64@17.12.0-beta.19 pg@8
if($LASTEXITCODE){throw 'PostgreSQL package installation failed'}
node scripts/local-db.cjs
if($LASTEXITCODE){throw 'Database initialization failed'}
