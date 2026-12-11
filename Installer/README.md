# DoThingsBot installer (Inno Setup)

Install Inno Setup 6 and Visual Studio Build Tools with .NET desktop build tools and the .NET Framework 4.8 targeting pack. The project also requires local Decal and Virindi libraries and registered COM references as before. Open the repository root in VS Code and press Ctrl+Shift+B, or run `powershell -File Installer\BuildInstaller.ps1` from the root. Use `-SkipBuild` to package an already-built Release/x86 output. Optional `-MSBuildPath` and `-InnoCompiler` override tool discovery.

Output: `Installer\Output\DoThingsBot-<file version>-Setup.exe`. Do not commit generated executables. The existing NSIS script is unchanged.

The installer uses the original plugin GUID, 32-bit registry view, and existing Decal Path when available. It does not modify Documents player data. Existing XML files are preserved on upgrade and uninstall; distribute changes to stock XML manually after backing up customizations. Virindi detection checks its default location only. Close all AC clients and Decal before installation. The installer is unsigned. 

Legacy NSIS installations: the old Windows uninstall entry may remain. Do not run the legacy uninstaller after installing the new package, because it can remove the shared plugin registration and DLLs. Test migration on a disposable Windows setup first. 

Validation checklist: clean build; fresh install on Windows with Decal/VVS; confirm one enabled plugin and successful login; upgrade with customized XML and pending player data; confirm disabled plugin remains disabled; uninstall and verify Documents and customized XML remain. Test legacy NSIS migration separately. This script has not been compiled or run on Windows yet.
