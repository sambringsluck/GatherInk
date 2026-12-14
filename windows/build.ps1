param([ValidateSet("win-x64","win-arm64")][string]$Runtime = "win-x64")
$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    $name = "GatherInk-0.1.0-$Runtime"
    $path = Join-Path "artifacts" $name
    dotnet run --project tests/Tests.csproj -c Release
    if ($LASTEXITCODE -ne 0) { throw "Core tests failed" }
    if (Test-Path $path) { Remove-Item $path -Recurse -Force }
    dotnet publish src/GatherInk.csproj -c Release -r $Runtime --self-contained true -o $path -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw "Publish failed" }
    if (!(Test-Path "$path/GatherInk.exe") -or !(Test-Path "$path/coreclr.dll")) { throw "Incomplete package" }
    Copy-Item ../LICENSE, README.md -Destination $path
    Compress-Archive -Path "$path/*" -DestinationPath "$path.zip" -Force
    Get-FileHash "$path.zip" -Algorithm SHA256
}
finally { Pop-Location }
