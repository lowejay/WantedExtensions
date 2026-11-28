# Wanted Extensions

![Wanted Extensions logo](https://raw.githubusercontent.com/lowejay/WantedExtensions/main/thunderstore/icon.png)

**Bigger reward chests. Paid notice rerolls. Settings your server controls.**

An independent add-on for [Wanted by Flap](https://thunderstore.io/c/valheim/p/Flap/Wanted/), built for Valheim co-op and dedicated servers. Requires **Wanted 1.0.2**.

[Source code](https://github.com/lowejay/WantedExtensions) · [Report an issue](https://github.com/lowejay/WantedExtensions/issues) · [Support on Ko-fi](https://ko-fi.com/lowejay)

**Experimental — version 0.1.6.** Automated checks pass; live validation of this build, including the SeneaL preview fix, remains pending. Test on a copied world before updating your main server. See [validation details](https://github.com/lowejay/WantedExtensions/blob/main/TESTING.md).

## What it adds

| Feature | Default behaviour |
| --- | --- |
| More reward space | **40 slots**: 5 columns × 8 rows, configurable by the server. |
| Player rerolls | **Shift + Use** on the board's wood to replace untaken notices. |
| Configurable payment | **100 Coins** per successful reroll; choose another inventory-item prefab and amount. |
| Notice count variation | **70%** same count, **15%** one fewer, **15%** one more. |
| Shared-board protection | A **2-second minimum lock** with busy/wait feedback; pending payments can keep it locked longer. |
| Live settings | Server config edits reload and sync to clients without a config restart. |
| Optional SeneaL support | Suppresses chest previews over the board's wood and notices, while retaining the chest preview. |

Wanted still handles its normal **dawn restock**. Rerolls leave player-held contracts, promised rewards and chest contents intact. Notice counts stay between one and Wanted's maximum; an empty board cannot be paid to restock.

## Install and play

1. Install Wanted **1.0.2** and Wanted Extensions on **every client and the dedicated server**. Keep the extension version the same everywhere. Gale installs package dependencies in the selected client profile; update the server separately.
2. Restart the server and game after installing or updating. Defaults work on the first launch. Allow about five seconds after joining for server settings to arrive.
3. Aim at the board's **wooden face** and press **Shift + Use** to request a reroll. Ordinary Use on notices and the chest keeps its usual role.

For manual installation, place `WantedExtensions.dll` in `BepInEx/plugins/WantedExtensions/` in the game or active manager profile, and do the same on the server. Install the listed dependencies too. Remove any older duplicate extension DLL/PDB when switching installation methods; keep your existing config and receipt files.

### Required dependencies

- BepInExPack Valheim **5.4.2360**
- Wanted **1.0.2**
- JsonDotNET **13.0.4**

SeneaL UI and other profile mods are optional.

## Server configuration

The first launch creates `BepInEx/config/friends.valheim.wantedextensions.cfg`. Updates preserve existing values.

```ini
[Chest]
Columns = 5
Rows = 8

[Reroll]
Enabled = true
CostItem = Coins
CostAmount = 100
SameChance = 70
MinusChance = 15
PlusChance = 15
CooldownSeconds = 2
```

| Setting | Accepted values |
| --- | --- |
| Chest size | 1–8 columns, 1–12 rows. Occupied cells prevent unsafe shrinking. |
| Reroll cost | 1–100000 items. Use an exact inventory-item prefab name, not a translated name, creature or building. Equipped items are excluded. |
| Chances | Each is a percentage; the three values must total 100. |
| Cooldown | 2–60 seconds. Pending payment reservations may last longer. |

Edit the **server's** active config and save it while the server runs. Stable edits usually reload in about two seconds, followed by up to five seconds for client sync. Client-only edits cannot change the server's price. Custom payment items must exist on the server and all clients. Pending rerolls keep their quoted price; chest resizing waits until the chest closes.

Keep the complete set of settings when saving. Invalid, incomplete or unreadable edits retain the last valid running settings and log the reason. Correct the file to recover without restarting. If the startup file is invalid, new rerolls stay unavailable until a complete valid file is saved.

To configure before the first launch, copy the supplied `friends.valheim.wantedextensions.cfg.example` from the plugin folder into `BepInEx/config/` and remove `.example` from its name. This step is optional. Replacing the plugin DLL still requires a restart.

## Compatibility and updating

- **Wanted 1.0.2 only.** Other Wanted versions require a compatibility review.
- **SeneaL UI 1.2.10:** optional preview compatibility is included. In-game verification is pending. If its API is unsupported, the extension logs a warning and retains the original preview behaviour. Other preview mods need separate investigation.
- **MultiUserChest:** its behaviour is preserved. No conflict has been reproduced; simultaneous chest use still needs in-game testing.
- **ServerCharacters:** save/disconnect/rollback testing is deferred. Full modpack compatibility is not established.
- **Settings sync:** includes the 0.1.5 dedicated-server fix. No config or receipt reset is needed.

A larger chest still has finite capacity: check that all reward stacks, coins and bonuses fit. Before uninstalling, resolve pending purchases and empty expanded Wanted chests; removing the plugin with extra rows occupied can strand items outside Wanted's original chest size.

Payment recovery uses local receipt files. Keep `friends.valheim.wantedextensions.receipts.json` and its backup in each client's config folder; do not delete or share them. Confirmed refunds wait for inventory space. Ambiguous crash/rollback states may need manual reconciliation, so a timeout alone does not establish that a refund is owed. Player, world and local receipt saves are not atomic, and this mod is not an anti-cheat system. Matching extension versions are not enforced at login.

## Help and bug reports

[Open a GitHub issue](https://github.com/lowejay/WantedExtensions/issues) with your Valheim, BepInEx, Wanted and extension versions, steps to reproduce, and the relevant section of `BepInEx/LogOutput.log`. Include relevant UI or chest mods. Remove credentials and private server details from public logs.

## Support development

If Wanted Extensions helps your server, you can support its development on **[Ko-fi](https://ko-fi.com/lowejay)**. Donations are optional; all features are available without donating.

## Credits

Wanted Extensions is maintained by [lowejay](https://github.com/lowejay). It requires [Wanted by Flap](https://thunderstore.io/c/valheim/p/Flap/Wanted/) and is not affiliated with or endorsed by Wanted's author. Game/Unity assets and third-party runtime DLLs are not bundled. Code and documentation were developed with AI assistance.

## Build from source

Use the .NET 8 SDK and reference assemblies from your Valheim installation and active BepInEx profile. Reference/game DLLs are not included in this repository.

```sh
dotnet build src/WantedExtensions -c Release -p:ValheimManagedDir="/path/to/Valheim/valheim_Data/Managed" -p:BepInExCoreDir="/path/to/profile/BepInEx/core"
dotnet run --project tests/WantedExtensions.Tests -c Release -- src/WantedExtensions/bin/Release/net48/WantedExtensions.dll 0.1.6.0
python -m unittest discover -s tests -p test_thunderstore_package.py
python tools/package_thunderstore.py
```

Windows paths are supported. Alternatively set VALHEIM_DIR to the game directory and BEPINEX_DIR to the active profile's BepInEx directory. The package builder requires Python and .NET on PATH; it validates the compiled DLL and produces a Thunderstore ZIP under artifacts/. It does not upload or deploy.

See [TESTING.md](TESTING.md) for validation scope and [docs/PUBLISHING.md](docs/PUBLISHING.md) for publishing and update instructions.
