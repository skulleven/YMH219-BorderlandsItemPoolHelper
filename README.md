# Borderlands 2 Item Pool Helper

A Windows desktop companion for **Borderlands 2** that reads the game's current map from memory (read-only, no DLL injection or memory writes) and displays an always-on-top **DevExpress** overlay showing which **Legendary+** items drop in the current area, who drops them, per-kill drop chances, and 50% / 90% confidence kill counts backed by **PostgreSQL**.

---

## Features

- **Read-Only UE3 Memory Hook (`GameHook`):** Attaches to `Borderlands2.exe` using `OpenProcess` (`PROCESS_VM_READ | PROCESS_QUERY_LIMITED_INFORMATION`) and `ReadProcessMemory`, resolves `GObjects` / `GNames` via configurable signatures in [`gamehook.json`](src/BorderlandsItemPoolHelper.App/gamehook.json), and walks `PersistentLevel -> TheWorld -> <MapCode>_P` to detect map transitions.
- **Always-On-Top Click-Through Overlay:** Transparent, topmost DevExpress `XtraForm` + `GridControl` showing **Item**, **Enemy**, **Chance/Kill**, **Kills 50%**, and **Kills 90%**. Falls back to your active **Hunt List** when the current map has no matching drops.
  - `Ctrl+Shift+O` — Toggle overlay visibility
  - `Ctrl+Shift+L` — Toggle click-through lock (unlock to drag/reposition)
  - *Tip:* Run Borderlands 2 in **Windowed** or **Borderless Windowed** mode so the overlay remains visible over the game.
- **Main Pool Browser (`MainForm`):** DevExpress `RibbonForm` to search/filter all drops, toggle **Legendary+ Only**, and check/uncheck items for your **Hunt List** (persisted in PostgreSQL).
- **PostgreSQL Loot Database (`database/`):** 50 versioned SQL scripts covering **285 items** and **79 locations** across:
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
  001_schema.sql                         # bl2 schema, enums, tables, view v_item_drop_chance
  002_functions.sql                      # upsert_location, upsert_item, upsert_drop, campaigns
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
  BorderlandsItemPoolHelper.Data/        # SqlMigrator & PgDropRepository (Npgsql)
  BorderlandsItemPoolHelper.GameHook/    # Win32ProcessMemory, PatternScanner, Ue3ObjectWalker
  BorderlandsItemPoolHelper.App/         # DevExpress WinForms UI, Overlay, DI Host, --dump-map
tests/
  BorderlandsItemPoolHelper.Core.Tests/
  BorderlandsItemPoolHelper.Data.Tests/  # Throwaway DB per run via BL2_TEST_PG
  BorderlandsItemPoolHelper.GameHook.Tests/
```

---

## Tech Stack

- **.NET 10** (`net10.0` / `net10.0-windows`, C# `latest`)
- **DevExpress WinForms** (`DevExpress.Win.Design` `26.1.5`)
- **PostgreSQL 18** with **Npgsql** (`9.0.3`)
- **Microsoft.Extensions.Hosting / Logging / Options** (`10.0.0`)
- **xUnit** (`2.9.3`)

---

## Setup & Usage

1. **PostgreSQL 18:** Create a database and role (with `CREATEDB` if running `Data.Tests`):
   ```sql
   CREATE ROLE bl2helper LOGIN PASSWORD '<your_password>' CREATEDB;
   CREATE DATABASE bl2helper OWNER bl2helper ENCODING 'UTF8' TEMPLATE template0;
   ```
2. **DevExpress NuGet Feed:** Add your personal DevExpress NuGet feed to `%APPDATA%\NuGet\NuGet.Config` (never commit keys to the repo).
3. **Connection String:** Store the connection string in user secrets (or set `BL2_PG`):
   ```powershell
   dotnet user-secrets set --project src/BorderlandsItemPoolHelper.App ConnectionStrings:Bl2 "Host=localhost;Port=5432;Database=bl2helper;Username=bl2helper;Password=<your_password>"
   ```
4. **Run the Application:**
   ```powershell
   dotnet run --project src/BorderlandsItemPoolHelper.App
   ```
   Migrations in `database/` run automatically on startup.
5. **Memory Hook Diagnostic (`--dump-map`):**
   ```powershell
   dotnet run --project src/BorderlandsItemPoolHelper.App -- --dump-map
   ```
   Prints the attached `Borderlands2` module base/size, resolved `GObjects` / `GNames` addresses, and detected `PersistentMapCode`.

---

## Running Tests

```powershell
$env:BL2_TEST_PG = "Host=localhost;Port=5432;Database=bl2helper;Username=bl2helper;Password=<your_password>"
dotnet test BorderlandsItemPoolHelper.slnx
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