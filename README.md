# Wanted Extensions

![Wanted Extensions logo](https://raw.githubusercontent.com/lowejay/WantedExtensions/main/thunderstore/icon.png)

**A fan-made extension for [Wanted by Flap](https://thunderstore.io/c/valheim/p/Flap/Wanted/). Install the original Wanted 1.0.2 mod first.**

Adds larger reward chests, paid notice rerolls and settings your server controls. Designed for Valheim co-op and dedicated servers.

This is an independent fan project, not an official Wanted release. Wanted's author has not been contacted about this project; no affiliation or endorsement is claimed.

[Original Wanted mod](https://thunderstore.io/c/valheim/p/Flap/Wanted/) · [Extension source code](https://github.com/lowejay/WantedExtensions) · [Feedback and feature requests](https://github.com/lowejay/WantedExtensions/issues)

**Wanted Extensions 0.1.9 is experimental.** This version number belongs to the extension; its required dependency is Wanted **1.0.2**. Automated checks pass; live validation of this build, including the SeneaL preview fix, remains pending. Test on a copied world before updating your main server. See [validation details](https://github.com/lowejay/WantedExtensions/blob/main/TESTING.md).

## What it adds

| Feature | Default behaviour |
| --- | --- |
| More reward space | **40 slots**: 5 columns × 8 rows, configurable by the server. |
| Full reward stacks | Splits large rewards across stacks and verifies the complete amount was inserted. |
| Player rerolls | **Shift + Use** on the board's wood to replace untaken notices. |
| Configurable payment | **100 Coins** per successful reroll; choose another inventory-item prefab and amount. |
| Notice count variation | **70%** same count, **15%** one fewer, **15%** one more. |
| Shared-board protection | A **2-second minimum lock** with busy/wait feedback; pending payments can keep it locked longer. |
| Optional daily caps | Per-board and per-character limits, both **off by default**; reset at dawn. |
| Live settings | Server config edits reload and sync to clients without a config restart. |
| Optional SeneaL support | Suppresses chest previews over the board's wood and notices, while retaining the chest preview. |

Wanted still handles its normal **dawn restock**. Rerolls leave player-held contracts, promised rewards and chest contents intact. **An empty board declines rerolls before checking or taking payment.**

Notice counts stay between **one and Wanted's configured maximum**. At one notice, a minus outcome keeps one; at the maximum, a plus outcome keeps the count unchanged. With the default chances, that means **85% unchanged / 15% add** at the minimum and **85% unchanged / 15% subtract** at the maximum. If the maximum is one, the count always stays one. Notices are still replaced on a successful reroll, even when the count stays the same.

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

## Large reward payouts

Version **0.1.9** adds protection against Wanted rewards being reduced to one stack. For example, a **1,600-Coin** reward is inserted as **999 + 601**, using the installed item's stack limit. Materials and other rewards use their own current stack limits, including modded limits. Wanted's chest-space check still applies: make room for the complete reward before handing in.

The extension verifies how many items were added. If insertion fails or adds an unexpected quantity, it attempts to restore the complete pre-hand-in chest, notices, requirements and paid markers. If an exact restoration cannot be verified, hand-ins pause and a local `friends.valheim.wantedextensions.reward-recovery.*.json` file is saved in the closing player's `BepInEx/config/` folder. Keep that file and contact an admin; do not repeatedly retry the claim.

Hand-in runs on the client closing the chest, so update **every client and the server to 0.1.9**. Look for `Wanted reward stack protection enabled` in the startup log. This prevents future truncation; **items lost before the fix are not automatically reimbursed** and need an admin to review the shortfall. In-game validation remains pending.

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

### Optional daily reroll limits

Both limits are **off by default**. Enable either one, or both, in the server config:

```ini
[DailyLimits]
BoardEnabled = false
BoardLimit = 5
PlayerEnabled = false
PlayerLimit = 3
```

- Set `BoardEnabled = true` to allow at most `BoardLimit` successful paid rerolls on each board per in-game day.
- Set `PlayerEnabled = true` to allow at most `PlayerLimit` successful paid rerolls by the same **character across every board in this world** per in-game day. This is a character limit, not a Steam-account limit.
- Amounts accept **1–1000**; a disabled toggle means unlimited. When both are enabled, both must have allowance available. Caps reset at dawn using Wanted's world-day clock, not real-world time. Normal dawn restocking does not count.
- The server reserves allowance before payment. Pending requests can temporarily hold allowance; failures, cancellations and expired reservations do not become successful usage. A paid request crossing dawn is checked against the new day before completion and can cancel/refund if that allowance is unavailable.

Changing boards or reconnecting does not reset a character's recorded usage. Server restarts preserve it in `BepInEx/config/friends.valheim.wantedextensions.limits.<worldUID>.json` and its backup. Keep these server files with world backups; never distribute them to clients or delete them to troubleshoot a payment. If storage is invalid or unavailable, limited rerolls wait or decline rather than silently resetting usage. A paid confirmation may keep the board locked while its result is recovered.

Live config edits can enable, disable or adjust the caps. Disabling them does not erase recorded usage. Rerolls started while both caps are off are not counted retroactively when caps are enabled later. Changing caps during a pending payment can cancel/refund the request. Keep **0.1.9 on the server and every client**; these cooperative limits are not an anti-cheat system. In-game quota/RPC validation remains pending.

## Compatibility and updating

- **Wanted 1.0.2 only.** Other Wanted versions require a compatibility review.
- **SeneaL UI 1.2.10:** optional preview compatibility is included. In-game verification is pending. If its API is unsupported, the extension logs a warning and retains the original preview behaviour. Other preview mods need separate investigation.
- **MultiUserChest:** its behaviour is preserved. No conflict has been reproduced; simultaneous chest use still needs in-game testing.
- **ServerCharacters:** save/disconnect/rollback testing is deferred. Full modpack compatibility is not established.
- **Settings sync:** includes the 0.1.5 dedicated-server fix. No config or receipt reset is needed.

A larger chest still has finite capacity: check that all reward stacks, coins and bonuses fit. Before uninstalling, resolve pending purchases and empty expanded Wanted chests; removing the plugin with extra rows occupied can strand items outside Wanted's original chest size.

Payment recovery uses local receipt files. Keep `friends.valheim.wantedextensions.receipts.json` and its backup in each client's config folder; do not delete or share them. Confirmed refunds wait for inventory space. Ambiguous crash/rollback states may need manual reconciliation, so a timeout alone does not establish that a refund is owed. Player, world and local receipt saves are not atomic, and this mod is not an anti-cheat system. Matching extension versions are not enforced at login.

## Feedback, feature requests and bug reports

Have an idea, a balance suggestion or a problem with Wanted Extensions? **[Post it in this extension's GitHub Issues](https://github.com/lowejay/WantedExtensions/issues/new)**. You can also [browse existing requests and reports](https://github.com/lowejay/WantedExtensions/issues).

For bugs, include your Valheim, BepInEx, Wanted and extension versions, steps to reproduce, and the relevant section of `BepInEx/LogOutput.log`. Include relevant UI or chest mods. Remove credentials and private server details from public logs.

For feedback about the original Wanted mod itself, use the author's links on the [original mod page](https://thunderstore.io/c/valheim/p/Flap/Wanted/).

## Support the original mod first

Wanted Extensions builds on **Wanted by Flap**. Please support the original creator first: visit the [Wanted mod page](https://thunderstore.io/c/valheim/p/Flap/Wanted/), share your appreciation and follow any support links the author provides there. The original project is also available on [GitHub](https://github.com/admiralflapplak/valheim-mods).

## Support this fan-made extension

After supporting the original mod, if you would also like to support lowejay's work on Wanted Extensions, you can do so on **[Ko-fi](https://ko-fi.com/lowejay)**. Donations are optional; all extension features are available without donating.

## Open-source license

The original Wanted Extensions code, tests, build tools and documentation are available under the **[MIT License](https://github.com/lowejay/WantedExtensions/blob/main/LICENSE)**. You may use, modify and redistribute them under its terms.

This license does not cover Wanted, external dependencies, game assets or the logo artwork. See [attribution and license scope](https://github.com/lowejay/WantedExtensions/blob/main/NOTICE.md) for details.

## Credits

Wanted Extensions is maintained by [lowejay](https://github.com/lowejay). It requires [Wanted by Flap](https://thunderstore.io/c/valheim/p/Flap/Wanted/) and is not affiliated with or endorsed by Wanted's author. Game/Unity assets and third-party runtime DLLs are not bundled. Code and documentation were developed with AI assistance.

## Build from source

Use the .NET 8 SDK and reference assemblies from your Valheim installation and active BepInEx profile. Reference/game DLLs are not included in this repository.

```sh
dotnet build src/WantedExtensions -c Release -p:ValheimManagedDir="/path/to/Valheim/valheim_Data/Managed" -p:BepInExCoreDir="/path/to/profile/BepInEx/core"
dotnet run --project tests/WantedExtensions.Tests -c Release -- src/WantedExtensions/bin/Release/net48/WantedExtensions.dll 0.1.9.0
python -m unittest discover -s tests -p test_thunderstore_package.py
python tools/package_thunderstore.py
```

Windows paths are supported. Alternatively set VALHEIM_DIR to the game directory and BEPINEX_DIR to the active profile's BepInEx directory. The package builder requires Python and .NET on PATH; it validates the compiled DLL and produces a Thunderstore ZIP under artifacts/. It does not upload or deploy.

See [TESTING.md](TESTING.md) for validation scope and [docs/PUBLISHING.md](docs/PUBLISHING.md) for publishing and update instructions.
