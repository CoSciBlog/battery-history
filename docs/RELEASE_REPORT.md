# Battery History 0.1.0-alpha.12

The December 16, 2026 alpha adds a forward battery-runtime forecast to History and brings live battery power, energy metrics, and the current session to the Dashboard. The tray icon refreshes more often, and collapsing the sidebar gives charts and cards the available space. [GitHub release](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.12) · [Changelog](../CHANGELOG.md)

The release includes Setup installers for x64, x86, and ARM64 and a combined `SHA256SUMS-0.1.0-alpha.12.txt` file. Each installer checks the target architecture and installs for the signed-in Windows account.

The packages were built with .NET SDK 10.0.405 and Inno Setup 7.1.1. They bundle .NET and ASP.NET Core 10.0.16 and Windows App SDK 2.7.0.

## Package verification

The installers are unsigned. Use `Get-FileHash -Algorithm SHA256` to compare each download against the checksum file. All packages include the project license, a package inventory, and available third-party notices. [Build status (German)](BUILD_STATUS.md) · [Signing (German)](SIGNING.md) · [Third-party notices](../THIRD_PARTY_NOTICES.md)

Native ARM64 and Windows 10 runtime tests and a full install, upgrade, and uninstall cycle in a test VM are pending.

## Building installers for future releases

```powershell
$compiler = ./scripts/Get-InstallerCompiler.ps1
./scripts/Publish.ps1 -Architecture x64 -Compiler $compiler
./scripts/Test-ReleaseArtifacts.ps1 -Architecture x64
```

The script verifies the compiler download with SHA-256 and Authenticode. `Publish.ps1` accepts `x64`, `x86`, and `ARM64`. You can also trigger a package build manually through GitHub Actions.

The build writes `BatteryHistory-Setup-<version>-<architecture>.exe` and `SHA256SUMS-<version>.txt` to `artifacts/release/<version>/<architecture>/`. The scripts read the version from `Directory.Build.props`. Combine the three checksum files under the same versioned name before uploading them to GitHub with the three installers.

[User guide (German)](USER_GUIDE.md) · [Release checklist (German)](RELEASE_CHECKLIST.md)
