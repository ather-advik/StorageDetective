# Storage Detective

Windows desktop storage analyzer built with C#, .NET 10 and WPF.

## Included
- Scan the current Windows user profile, the Windows system drive, or both.
- Recursive folder-size calculation and largest-file discovery.
- Search by file/folder name or path; filter by type and scan scope.
- Background scanning with cancellation and progress.
- SQLite persistence.
- Skips symbolic links, junctions, and other reparse points.
- Read-only: no files are deleted, moved, or modified.

## Requirements
- Windows 10/11
- .NET 10 SDK
- Visual Studio 2022 (17.14+) with the **.NET desktop development** workload, or the .NET 10 SDK alone.

## Run
Extract the ZIP, open `StorageDetective.sln`, or run:

```powershell
dotnet restore
dotnet run --project .\StorageDetective\StorageDetective.csproj
```

Publish a self-contained 64-bit Windows build:

```powershell
dotnet publish .\StorageDetective\StorageDetective.csproj -c Release -r win-x64 --self-contained true
```

## Scan semantics
- **User Folder** scans the current account profile, e.g. `C:\Users\YourName`.
- **C Drive** scans the Windows system drive.
- **Both** scans the system drive once and labels paths inside the current user profile as User Folder. This avoids scanning/counting the profile twice.
- Folder sizes are sums of accessible regular-file lengths. Inaccessible locations are skipped and counted as errors.
- File lengths are logical sizes, not guaranteed physical disk allocation.
- Database: `%LOCALAPPDATA%\Storage Detective\storage_results.db`.
- A new scan replaces the previous scan results.
- The grid shows up to 5,000 matching rows, largest first.

## Safety
This is an analyzer, not an automatic cleaner. Old files and `.exe` files are not automatically safe to delete. Uninstall applications through Windows Settings. Do not manually remove files from Windows, Program Files, ProgramData, or AppData based only on age or extension.

## GitHub
```powershell
git init
git add .
git commit -m "Initial Storage Detective release"
git branch -M main
git remote add origin https://github.com/YOUR-USERNAME/StorageDetective.git
git push -u origin main
```

Duplicate detection, cleanup recommendations, treemap visualization, and cleanup/recovery workflows are not included in this initial release.
