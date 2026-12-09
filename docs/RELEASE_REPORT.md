# Battery History 0.1.0-alpha.9

The December 9, 2026 alpha adds a Windows power plan switcher and CPU readings to the notification area. The Sessions page adds a timeline, and the Dashboard and History charts distinguish charging from AC power and show estimated time to full charge when available. [GitHub release](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.9) · [Changelog](../CHANGELOG.md)

The release includes an installer and a portable ZIP for x64, x86, and ARM64, along with a combined `SHA256SUMS-0.1.0-alpha.9.txt` file. Each installer checks the target architecture and installs for the signed-in Windows account.

The packages were built with .NET SDK 10.0.405 and Inno Setup 7.1.1. They bundle .NET and ASP.NET Core 10.0.16 and Windows App SDK 2.7.0.

## Package verification

The installers are unsigned. Use `Get-FileHash -Algorithm SHA256` to compare each download against the checksum file. All packages include the project license, a package inventory, and available third-party notices. [Build status (German)](BUILD_STATUS.md) · [Signing (German)](SIGNING.md) · [Third-party notices](../THIRD_PARTY_NOTICES.md)

Native ARM64 and Windows 10 runtime tests and a full install, upgrade, and uninstall cycle in a test VM are pending.

## Building the packages

```powershell
$compiler = ./scripts/Get-InstallerCompiler.ps1
./scripts/Publish.ps1 -Architecture x64 -Compiler $compiler
```

The script verifies the compiler download with SHA-256 and Authenticode. `Publish.ps1` accepts `x64`, `x86`, and `ARM64`. You can also trigger a package build manually through GitHub Actions.

The build writes each architecture to `artifacts/release/<version>/<architecture>/`. The scripts get the version from `Directory.Build.props` and name the files `BatteryHistory-Setup-<version>-<architecture>.exe`, `BatteryHistory-Portable-<version>-<architecture>.zip`, and `SHA256SUMS-<version>.txt`. Combine the three checksum files under the same versioned name before uploading them to GitHub. Each checksum entry uses the name of the corresponding download.

[User guide (German)](USER_GUIDE.md) · [Release checklist (German)](RELEASE_CHECKLIST.md)
