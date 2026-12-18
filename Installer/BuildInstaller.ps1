param(
    [switch]$SkipBuild,
    [string]$MSBuildPath,
    [string]$InnoCompiler
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'DoThingsBot.csproj'
$filterProject = Join-Path $root 'DoThingsBot.Filter\DoThingsBot.Filter.csproj'

$pf86 = ${env:ProgramFiles(x86)}
$pf = ${env:ProgramFiles}

# Locate MSBuild and compile projects
if (-not $SkipBuild) {

    if (-not $MSBuildPath) {
        $vswhere = Join-Path $pf86 'Microsoft Visual Studio\Installer\vswhere.exe'

        if (Test-Path $vswhere) {
            $MSBuildPath = & $vswhere -latest -products '*' `
                -requires Microsoft.Component.MSBuild `
                -find 'MSBuild\Current\Bin\MSBuild.exe' |
                Select-Object -First 1
        }

        if (-not $MSBuildPath) {
            $MSBuildPath = (Get-Command MSBuild.exe `
                -ErrorAction SilentlyContinue).Source
        }
    }

    if (-not $MSBuildPath -or -not (Test-Path $MSBuildPath)) {
        throw 'Install Visual Studio Build Tools with .NET desktop build tools and the .NET Framework 4.8 targeting pack.'
    }

    # Build DoThingsBot
    Write-Host "`nBuilding DoThingsBot..." -ForegroundColor Cyan

    & $MSBuildPath $project /restore /t:Rebuild `
        /p:RestorePackagesConfig=true `
        /p:Configuration=Release `
        /p:Platform=x86

    if ($LASTEXITCODE -ne 0) {
        throw "DoThingsBot build failed ($LASTEXITCODE)"
    }

    # Build DoThingsBot Network Filter
    Write-Host "`nBuilding DoThingsBot.Filter..." -ForegroundColor Cyan

    & $MSBuildPath $filterProject /restore /t:Rebuild `
        /p:RestorePackagesConfig=true `
        /p:Configuration=Release `
        /p:Platform=AnyCPU

    if ($LASTEXITCODE -ne 0) {
        throw "DoThingsBot.Filter build failed ($LASTEXITCODE)"
    }
}

# Verify required assemblies
Write-Host "`nValidating release assemblies..." -ForegroundColor Cyan

$dll = Join-Path $root 'bin\net48\DoThingsBot.dll'
$filterDll = Join-Path $root 'DoThingsBot.Filter\bin\Release\DoThingsBot.Filter.dll'

if (-not (Test-Path $dll -PathType Leaf)) {
    throw "Missing release assembly: $dll"
}

if (-not (Test-Path $filterDll -PathType Leaf)) {
    throw "Missing filter release assembly: $filterDll"
}

Write-Host "Found DoThingsBot.dll" -ForegroundColor Green
Write-Host "Found DoThingsBot.Filter.dll" -ForegroundColor Green

# Determine installer version from main assembly
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($dll).FileVersion

if ($version -notmatch '^\d+\.\d+\.\d+\.\d+$') {
    throw "Unexpected file version: $version"
}

# Locate Inno Setup compiler
if (-not $InnoCompiler) {
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue

    if ($cmd) {
        $InnoCompiler = $cmd.Source
    }
    else {
        $InnoCompiler = Join-Path $pf 'Inno Setup 7\ISCC.exe'
    }
}

if (-not (Test-Path $InnoCompiler)) {
    throw 'Install Inno Setup or pass -InnoCompiler with the path to ISCC.exe.'
}

# Compile installer
Write-Host "`nBuilding DoThingsBot $version installer..." -ForegroundColor Cyan

& $InnoCompiler "/DAppVersion=$version" `
    (Join-Path $PSScriptRoot 'DoThingsBot.iss')

if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup failed ($LASTEXITCODE)"
}

# Verify installer output
$installer = Join-Path $PSScriptRoot "Output\DoThingsBot-$version-Setup.exe"

if (-not (Test-Path $installer -PathType Leaf)) {
    throw "Installer output not found: $installer"
}

Write-Host "`nInstaller successfully built!" -ForegroundColor Green
Write-Host "Version: $version"
Write-Host "Installer: $installer"