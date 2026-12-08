$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
  dotnet build API/Resources.API.csproj -c Release
  if ($LASTEXITCODE -ne 0) { throw 'API build failed' }
  dotnet build Core/Resources.Core.csproj -c Release
  if ($LASTEXITCODE -ne 0) { throw 'Core build failed' }
  dotnet run --project Tests/Resources.Tests.csproj -c Release -- (Join-Path $PSScriptRoot 'Data')
  if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
} finally { Pop-Location }
