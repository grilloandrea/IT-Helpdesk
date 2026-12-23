$ErrorActionPreference = "Stop"

$projectDirectory = $PSScriptRoot
$projectPath = Join-Path $projectDirectory "Helpdesk.E2ETests.csproj"
$outputDirectory = Join-Path $projectDirectory "bin\Release\net10.0"
$playwrightScript = Join-Path $outputDirectory "playwright.ps1"

$env:PLAYWRIGHT_BROWSERS_PATH = Join-Path $projectDirectory ".playwright"

dotnet build $projectPath -c Release --nologo
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $playwrightScript install chromium
exit $LASTEXITCODE
