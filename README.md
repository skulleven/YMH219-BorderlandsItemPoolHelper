# Borderlands 2 Item Pool Helper

A cross-platform (**Windows** & **Linux Proton**) desktop companion for **Borderlands 2** that reads the game's current map from memory (read-only, no DLL injection or memory writes) and displays an always-on-top ECHO-net overlay showing which **Legendary+** items drop in the current area (in **bold**) alongside your off-map **Hunt List** items, who drops them, per-kill drop chances, and 50% / 90% confidence kill counts backed by an embedded **SQLite** database.

---

## Features

- **Read-Only UE3 Memory Hook (`GameHook`):**
  - **Windows:** Attaches to `Borderlands2.exe` using `OpenProcess` (`PROCESS_VM_READ | PROCESS_QUERY_LIMITED_INFORMATION`) and `ReadProcessMemory`.
  - **Linux (Proton only):** Scans `/proc/<pid>/cmdline` and `/proc/<pid>/maps` for the Windows `Borderlands2.exe` process running under Proton/Wine (explicitly rejecting the native Linux ELF `Borderlands2` build and Steam/Proton launcher wrappers), verifies the `MZ` PE header, and reads memory via `process_vm_readv`.
  - Resolves `GObjects` / `GNames` via configurable signatures in [`gamehook.json`](src/BorderlandsItemPoolHelper.App/gamehook.json), and walks `PersistentLevel -> TheWorld -> <MapCode>_P` to detect map transitions.
- **Always-On-Top Click-Through Overlay:** Transparent, topmost DevExpress `XtraForm` + `GridControl` showing **Item**, **Enemy**, **Chance/Kill**, **Kills 50%**, and **Kills 90%**. Falls back to your active **Hunt List** when the current map has no matching drops.
  - `Ctrl+Shift+O` — Toggle overlay visibility
  - `Ctrl+Shift+L` — Toggle click-through lock (unlock to drag/reposition)
  - *Tip:* Run Borderlands 2 in **Windowed** or **Borderless Windowed** mode so the overlay remains visible over the game.
- **Main Pool Browser (`MainForm`):** DevExpress `RibbonForm` to search/filter all drops, toggle **Legendary+ Only**, and check/uncheck items for your **Hunt List** (persisted in SQLite).
- **SQLite Loot Database (`database/`):** 50 versioned SQL scripts covering **285 items** and **79 locations** across:
  - Base Game (including Slaughter Arenas & Terramorphous Peak)
  - *Captain Scarlett and Her Pirate's Booty*
  - *Mr. Torgue's Campaign of Carnage*
  - *Sir Hammerlock's Big Game Hunt*
  - *Tiny Tina's Assault on Dragon Keep*
  - *Commander Lilith & the Fight for Sanctuary*
  - *Ultimate Vault Hunter Upgrade Pack 2: Raid on Digistruct Peak*
  - *Headhunter Packs 1–5* (*Hallowed Hollow*, *Wattle Gobbler*, *Mercenary Day*, *Wedding Day Massacre*, *Wam Bam Island*)

---

## Solution Structure

```text
BorderlandsItemPoolHelper.slnx
Directory.Build.props                    # net10.0, Nullable=enable, TreatWarningsAsErrors=true
Directory.Packages.props                 # Central package versions
database/
  001_schema.sql                         # SQLite 3 schema, tables, view v_item_drop_chance
  002_functions.sql                      # Campaign seed rows (idempotent)
  010_items.sql                          # Base game item catalog
  011_items_dlc.sql                      # Campaign DLC item catalog
  012_items_extended.sql                 # Extended items (Lootlemon / Digistruct / Headhunters)
  020_locations.sql                      # Base game locations
  021_locations_dlc.sql                  # DLC locations
  022_locations_extended.sql             # Extended Base, DLC, Digistruct Peak & Headhunter maps
  pools/101..131_*.sql                   # Base game & Digistruct Peak loot pools
  pools/201..211_*.sql                   # Campaign DLC, Digistruct Peak & Headhunter pools
src/
  BorderlandsItemPoolHelper.Core/        # Domain models, interfaces, DropMath
  BorderlandsItemPoolHelper.Data/        # SqliteConnectionFactory, SqlMigrator, SqliteDropRepository
  BorderlandsItemPoolHelper.GameHook/    # Win32ProcessMemory, LinuxProtonProcessMemory, PatternScanner, Ue3ObjectWalker
  BorderlandsItemPoolHelper.App/         # Windows DevExpress WinForms ECHO-net UI, Overlay, DI Host, --dump-map
  BorderlandsItemPoolHelper.App.Linux/   # Linux Avalonia ECHO-net UI, KDE Wayland/XWayland Overlay, DI Host, --dump-map
build.proj                               # Platform build flag (-p:TargetOs=windows | linux | all)
BorderlandsItemPoolHelper.Windows.slnx   # Windows-only solution
BorderlandsItemPoolHelper.Linux.slnx     # Linux-only solution
tests/
  BorderlandsItemPoolHelper.Core.Tests/
  BorderlandsItemPoolHelper.Data.Tests/  # Throwaway temp SQLite .db file per test
  BorderlandsItemPoolHelper.GameHook.Tests/
```

---

## Tech Stack

- **.NET 10** (`net10.0` / `net10.0-windows`, C# `latest`)
- **Windows UI:** DevExpress WinForms (`DevExpress.Win.Design` `26.1.5`)
- **Linux UI:** Avalonia (`11.3.13`) targeting KDE Plasma on Wayland (with XWayland click-through interop)
- **SQLite 3** with **Microsoft.Data.Sqlite** (`10.0.0`, `SQLitePCLRaw.lib.e_sqlite3` `2.1.14`)
- **Microsoft.Extensions.Hosting / Logging / Options** (`10.0.0`)
- **xUnit** (`2.9.3`)

---

## Setup & Usage

1. **DevExpress NuGet Feed:** Add your personal DevExpress NuGet feed to `%APPDATA%\NuGet\NuGet.Config` (never commit keys to the repo).
2. **Run the Application:**
   ```powershell
   dotnet run --project src/BorderlandsItemPoolHelper.App
   ```
   By default, the app creates and migrates an embedded SQLite database at `%LOCALAPPDATA%\BorderlandsItemPoolHelper\bl2helper.db`.
3. *(Optional)* **Override Database Path:** Set `ConnectionStrings:Bl2` in user secrets or the `BL2_DB` environment variable:
   ```powershell
   dotnet user-secrets set --project src/BorderlandsItemPoolHelper.App ConnectionStrings:Bl2 "Data Source=C:\path\to\bl2helper.db"
   ```
4. **Memory Hook Diagnostic (`--dump-map`):**
   ```powershell
   dotnet run --project src/BorderlandsItemPoolHelper.App -- --dump-map
   ```
   Prints the attached `Borderlands2` module base/size, resolved `GObjects` / `GNames` addresses, and detected `PersistentMapCode`.

---

## Building by Target OS (`-p:TargetOs`)

Use `build.proj` to build or test strictly for **Linux** (no Windows SDK or DevExpress packages required) or **Windows**:

```bash
# Linux only (Core, Data, GameHook, App.Linux + cross-platform tests)
dotnet build build.proj -p:TargetOs=linux
dotnet test  build.proj -p:TargetOs=linux

# Windows only (Core, Data, GameHook, App [DevExpress] + all Windows tests)
dotnet build build.proj -p:TargetOs=windows
dotnet test  build.proj -p:TargetOs=windows

# Both targets
dotnet build build.proj -p:TargetOs=all
```

Platform-specific solution files (`BorderlandsItemPoolHelper.Linux.slnx` and `BorderlandsItemPoolHelper.Windows.slnx`) are also provided.

---

## Linux (Proton + KDE Plasma Wayland + Multi-GPU Laptops) Setup

1. **Force Proton in Steam:** Right-click *Borderlands 2* → **Properties** → **Compatibility** → enable **Force the use of a specific Steam Play compatibility tool** (Proton). The Linux hook intentionally ignores the native Linux ELF build.
2. **Allow `process_vm_readv`:** Grant `CAP_SYS_PTRACE` to the published binary (recommended) or temporarily relax Yama ptrace:
   ```bash
   sudo setcap cap_sys_ptrace=eip ./BorderlandsItemPoolHelper.App.Linux
   # or temporarily: sudo sysctl -w kernel.yama.ptrace_scope=0
   ```
3. **KWin Wayland Overlay (`zwlr_layer_shell_v1` `LAYER_OVERLAY`):**
   - On KDE Plasma Wayland, the overlay automatically connects directly to `$XDG_RUNTIME_DIR/$WAYLAND_DISPLAY`, binds `zwlr_layer_shell_v1`, and creates a `ZWLR_LAYER_SHELL_V1_LAYER_OVERLAY` (`layer = 3`) `wl_shm` surface with `keyboard_interactivity = NONE` and an empty `wl_region` (`wl_surface.set_input_region`) for true compositor-level click-through **above Fullscreen and Fullscreen Windowed XWayland/Proton games** — no manual KWin Window Rules required.
   - Use the **CORNER** button in the sidebar to move the overlay between `TopRight`, `TopLeft`, `BottomLeft`, and `BottomRight`.
4. **Multi-GPU Hybrid Laptops (NVIDIA + Intel / AMD Optimus & PRIME):**
   - On hybrid NVIDIA + Intel laptops, `Auto` mode automatically keeps the helper UI off the NVIDIA dGPU (`Software` + `wl_shm` Wayland overlay) so it never collides with Proton's NVIDIA PRIME Render Offload or triggers XWayland explicit-sync stalls/black frames.
   - Launch Borderlands 2 in Steam with:
     ```bash
     __NV_PRIME_RENDER_OFFLOAD=1 __GLX_VENDOR_LIBRARY_NAME=nvidia __VK_LAYER_NV_optimus=NVIDIA_only %command%
     ```
   - Override the helper's GPU policy if needed (e.g. MUX switch / external monitor wired directly to NVIDIA):
     ```bash
     dotnet run --project src/BorderlandsItemPoolHelper.App.Linux -- --gpu=auto      # default (safe for hybrid Intel+NVIDIA)
     dotnet run --project src/BorderlandsItemPoolHelper.App.Linux -- --gpu=intel     # force Intel iGPU (EGL/Software)
     dotnet run --project src/BorderlandsItemPoolHelper.App.Linux -- --gpu=nvidia    # force NVIDIA PRIME offload (GLX)
     dotnet run --project src/BorderlandsItemPoolHelper.App.Linux -- --gpu=software  # pure CPU software rendering
     ```
5. **Diagnostics on Linux:**
   ```bash
   dotnet run --project src/BorderlandsItemPoolHelper.App.Linux -- --gpu-info
   dotnet run --project src/BorderlandsItemPoolHelper.App.Linux -- --dump-map
   ```

---

## Running Tests

No external database server or environment variables are required:

```powershell
dotnet test build.proj -p:TargetOs=windows
dotnet test build.proj -p:TargetOs=linux
```

---

## Sources

Only sources directly used while building and verifying this repository:

- **Lootlemon — Borderlands 2 Database** (weapons, shields, grenade mods, relics, class mods, rarities, manufacturers, and dedicated drop sources):
  - https://www.lootlemon.com/db/borderlands-2/weapons
  - https://www.lootlemon.com/db/borderlands-2/shields
  - https://www.lootlemon.com/db/borderlands-2/grenade-mods
  - https://www.lootlemon.com/db/borderlands-2/relics
  - https://www.lootlemon.com/db/borderlands-2/class-mods
- **Local Borderlands 2 Game Files (`WillowGame/CookedPCConsole` & `DLC/*/Lic/Content` `*_P.upk`):** Used to verify exact Unreal Engine 3 persistent map package codes across the base game, Campaign DLCs, Digistruct Peak, and Headhunter Packs.
- **Community UnrealSDK (`bl-sdk`) Layout:** Starting `GObjects` / `GNames` signatures and `UObject` / `FNameEntry` offsets in [`gamehook.json`](src/BorderlandsItemPoolHelper.App/gamehook.json), verified against live `Borderlands2.exe` process memory.
- **Borderlands Wiki (Fandom), MentalMars, Steam Community, Apocalyptech (`apocalyptech.com`), OTDH Loot Maps (`otdhlootmaps.com`), and `r/Borderlands2`:** Consulted via web search for DLC drop mechanics, Headhunter pack behavior, Torgue/Seraph vendor rules, and map code cross-checks.