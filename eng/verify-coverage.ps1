[CmdletBinding()]
param(
    [Parameter()]
    [string]$Solution = "Axolotl.sln",

    [Parameter()]
    [string]$Configuration = "Release",

    [Parameter()]
    [switch]$NoBuild,

    [Parameter()]
    [string]$CoverageReport
)

$ErrorActionPreference = "Stop"

$repositoryRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$solutionPath = Join-Path $repositoryRoot $Solution
$settingsPath = Join-Path $repositoryRoot "coverage.runsettings"
$runDirectory = Join-Path $repositoryRoot ("artifacts/coverage/" + (Get-Date -Format "yyyyMMddHHmmss"))
$summaryDirectory = Join-Path $runDirectory "summary"

if (-not (Test-Path -LiteralPath $solutionPath)) {
    throw "The solution file '$solutionPath' was not found."
}

if (-not (Test-Path -LiteralPath $settingsPath)) {
    throw "The coverage settings file '$settingsPath' was not found."
}

New-Item -ItemType Directory -Path $runDirectory -Force | Out-Null

& dotnet tool restore
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$testArguments = @(
    "test",
    $solutionPath,
    "--configuration", $Configuration,
    "--settings", $settingsPath,
    "--collect:XPlat Code Coverage",
    "--no-restore",
    "--logger", "trx",
    "--results-directory", $runDirectory,
    "--verbosity", "minimal"
)

if ($NoBuild) {
    $testArguments += "--no-build"
}

& dotnet @testArguments
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$coverageFiles = Get-ChildItem -LiteralPath $runDirectory -Filter "coverage.cobertura.xml" -Recurse
if ($coverageFiles.Count -eq 0) {
    throw "The test run did not produce Cobertura coverage files."
}

$reportPattern = Join-Path $runDirectory "**/coverage.cobertura.xml"
& dotnet tool run reportgenerator "-reports:$reportPattern" "-targetdir:$summaryDirectory" "-reporttypes:Cobertura;TextSummary"
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$summaryPath = Join-Path $summaryDirectory "Cobertura.xml"
if (-not (Test-Path -LiteralPath $summaryPath)) {
    throw "ReportGenerator did not produce '$summaryPath'."
}

[xml]$coverage = Get-Content -LiteralPath $summaryPath
$lineRate = [decimal]$coverage.coverage.'line-rate'
$branchRate = [decimal]$coverage.coverage.'branch-rate'

Write-Host "Line coverage: $($lineRate * 100)%"
Write-Host "Branch coverage: $($branchRate * 100)%"

if ($lineRate -ne [decimal]1 -or $branchRate -ne [decimal]1) {
    throw "Coverage must be 100% for lines and branches."
}


if ($CoverageReport) {
    Copy-Item -LiteralPath $summaryPath -Destination $CoverageReport
}
