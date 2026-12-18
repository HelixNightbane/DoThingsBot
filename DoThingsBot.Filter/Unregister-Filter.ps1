$ErrorActionPreference = 'Stop'
$registry = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine,[Microsoft.Win32.RegistryView]::Registry32)
try { $registry.DeleteSubKeyTree('SOFTWARE\Decal\NetworkFilters\{87B8F70B-6DA3-43F0-A68B-BBA326075802}', $false) } finally { $registry.Dispose() }
Write-Host 'DoThingsBot Filter unregistered.'
