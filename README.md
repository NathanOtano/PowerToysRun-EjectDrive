# PowerToys Run Eject

Local PowerToys Run plugin for ejecting removable or external drives from the launcher.

Use PowerToys Run with:

```text
eject F
eject F:
eject OT
eject MUSIC
```

The plugin matches drive letter, root path, volume label, disk model, physical disk id, and PnP id. It only proposes drives detected as removable or external, and it asks Windows Plug and Play to eject the underlying device.

## Build

```powershell
dotnet build
```

## Install

Preview the install target:

```powershell
pwsh -NoProfile -File scripts/install-plugin.ps1
```

Build, copy to PowerToys Run, and reload PowerToys Run:

```powershell
pwsh -NoProfile -File scripts/install-plugin.ps1 -Apply -RestartPowerToysRun
```

## Smoke Check

```powershell
dotnet run --project tools/EjectPluginSmoke -- --query H
```

The smoke tool only lists matching drives. It does not eject anything.

## Release Asset

Build the release output and zip the plugin folder contents, excluding `.pdb` files:

```powershell
dotnet build PowerToys_Run_Eject.slnx -c Release
```
