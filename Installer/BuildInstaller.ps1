param([switch]$SkipBuild, [string]$MSBuildPath, [string]$InnoCompiler)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'DoThingsBot.csproj'
$pf86 = ${env:ProgramFiles(x86)}
$pf = ${env:ProgramFiles}
if (-not $SkipBuild) {
    if (-not $MSBuildPath) {
        $vswhere = Join-Path $pf86 'Microsoft Visual Studio\Installer\vswhere.exe'
        if (Test-Path $vswhere) {
            $MSBuildPath = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\MSBuild.exe' | Select-Object -First 1
        }
        if (-not $MSBuildPath) { $MSBuildPath = (Get-Command MSBuild.exe -ErrorAction SilentlyContinue).Source }
    }
    if (-not $MSBuildPath -or -not (Test-Path $MSBuildPath)) { throw 'Install Visual Studio Build Tools with .NET desktop build tools and the .NET Framework 4.8 targeting pack.' }
    & $MSBuildPath $project /restore /t:Rebuild /p:RestorePackagesConfig=true /p:Configuration=Release /p:Platform=x86
    if ($LASTEXITCODE -ne 0) { throw "MSBuild failed ($LASTEXITCODE)" }
}
$dll = Join-Path $root 'bin\net48\DoThingsBot.dll'
if (-not (Test-Path $dll)) { throw "Missing release assembly: $dll" }
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($dll).FileVersion
if ($version -notmatch '^\d+\.\d+\.\d+\.\d+$') { throw "Unexpected file version: $version" }
if (-not $InnoCompiler) {
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { $InnoCompiler = $cmd.Source }
    else { $InnoCompiler = Join-Path $pf 'Inno Setup 7\ISCC.exe' }
}
if (-not (Test-Path $InnoCompiler)) { throw 'Install Inno Setup or pass -InnoCompiler with the path to ISCC.exe.' }
& $InnoCompiler "/DAppVersion=$version" (Join-Path $PSScriptRoot 'DoThingsBot.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed ($LASTEXITCODE)" }
Write-Host "Installer: $PSScriptRoot\Output\DoThingsBot-$version-Setup.exe"
