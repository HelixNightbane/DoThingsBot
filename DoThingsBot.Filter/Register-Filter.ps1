param([string]$FilterPath = "$PSScriptRoot\bin\Release")
$ErrorActionPreference = 'Stop'
$guid = '{87B8F70B-6DA3-43F0-A68B-BBA326075802}'
$FilterPath = [IO.Path]::GetFullPath($FilterPath)
if (!(Test-Path (Join-Path $FilterPath 'DoThingsBot.Filter.dll') -PathType Leaf)) { throw "Filter DLL not found in $FilterPath" }
$registry = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine,[Microsoft.Win32.RegistryView]::Registry32)
try {
    $key = $registry.CreateSubKey("SOFTWARE\Decal\NetworkFilters\$guid")
    try {
        $key.SetValue('', 'DoThingsBot Filter')
        $key.SetValue('Enabled',1,[Microsoft.Win32.RegistryValueKind]::DWord)
        $key.SetValue('Assembly','DoThingsBot.Filter.dll')
        $key.SetValue('Path',$FilterPath)
        $key.SetValue('Object','DoThingsBot.Filter.FilterCore')
        $key.SetValue('Surrogate','{71A69713-6593-47EC-0002-0000000DECA1}')
    } finally { $key.Dispose() }
} finally { $registry.Dispose() }
Write-Host "Registered DoThingsBot Filter: $FilterPath"
