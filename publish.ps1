# Builds self-contained, single-file packages: server, console client and graphical client.
# Usage:  .\publish.ps1                 (win-x64 and linux-x64)
#         .\publish.ps1 osx-arm64 osx-x64   (any runtime identifiers you name)
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Runtimes = @("win-x64", "linux-x64"))

# "Continue" rather than "Stop": Windows PowerShell 5.1 would otherwise abort on any
# informational text dotnet writes to stderr. Failures are caught through $LASTEXITCODE.
$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
foreach ($rid in $Runtimes) {
    $out = Join-Path $root "publish\$rid"
    Write-Host "==> $rid -> $out"
    foreach ($proj in @("src\Galtrader.Server", "src\Galtrader.Client", "src\Galtrader.ClientGui")) {
        dotnet publish (Join-Path $root $proj) -c Release -r $rid --self-contained true `
            -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none `
            -o $out -nologo -v q
        if ($LASTEXITCODE -ne 0) { throw "publish failed for $proj ($rid)" }
    }
    Copy-Item (Join-Path $root "galtrader.conf") $out -Force
    Copy-Item (Join-Path $root "README.md") $out -Force
    if ($rid -like "osx*") {
        Copy-Item (Join-Path $root "macos-setup.sh") $out -Force
        # wrap the graphical client in an application bundle so Finder and the Dock treat it as an app
        $app = Join-Path $out "Galactic Trader.app"
        New-Item -ItemType Directory -Force (Join-Path $app "Contents\MacOS") | Out-Null
        New-Item -ItemType Directory -Force (Join-Path $app "Contents\Resources") | Out-Null
        Move-Item (Join-Path $out "Galtrader.ClientGui") (Join-Path $app "Contents\MacOS\Galtrader.ClientGui") -Force
        Copy-Item (Join-Path $root "src\Galtrader.ClientGui\macos\Info.plist") (Join-Path $app "Contents\Info.plist") -Force
    }
    Get-ChildItem $out | Format-Table Name, @{n = "MB"; e = { [math]::Round($_.Length / 1MB, 1) } } -AutoSize
}
