param([int]$Steps = 10)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
  dotnet run --project Benchmarks/Resources.Benchmarks.csproj -c Release -- (Join-Path $PSScriptRoot 'Data') (Join-Path $PSScriptRoot 'benchmarks.csv') $Steps
  if ($LASTEXITCODE -ne 0) { throw 'Benchmark failed' }
} finally { Pop-Location }
