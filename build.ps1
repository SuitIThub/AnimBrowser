# Builds the Anim Browser for HS2, AI and KKS and runs the tests.
# Optional: -Install "D:\Honey Select\BepInEx\plugins\HS2-Sandbox" copies the HS2 DLL there.
param([string]$Install)
$ErrorActionPreference = "Stop"
dotnet build "$PSScriptRoot\AnimBrowser.sln" -c Release
if ($LASTEXITCODE) { exit $LASTEXITCODE }
dotnet test "$PSScriptRoot\tests\AnimBrowser.Tests" -c Release --no-build
if ($LASTEXITCODE) { exit $LASTEXITCODE }
if ($Install) {
    Copy-Item "$PSScriptRoot\targets\HS2\AnimBrowser\bin\Release\HS2Sandbox.AnimBrowser.dll" $Install -Force
    Write-Host "Installed to $Install"
}
