# Validation

## Automated checks

The 0.1.4 reference-assembly build succeeded with no warnings or errors. Seventy-three code/artifact checks passed: 69 rule, maintenance, notification, RPC-binding, inventory-signature and config-reload checks, plus four checks against the compiled assembly. Eighteen Python package tests passed.

```sh
dotnet run --project tests/WantedExtensions.Tests -c Release -- src/WantedExtensions/bin/Release/net48/WantedExtensions.dll 0.1.4.0
python -m unittest discover -s tests -p test_thunderstore_package.py
```

The independent fixtures cover the 70/15/15 distribution and boundaries, safe dimension fitting, transaction cancellation/duplicates, isolated maintenance failures, notification API changes, registered chest response identity, and supported inventory API signatures. Package tests cover manifest fields, dependency syntax, icon format/size/integrity, encoding, ZIP paths and disallowed payloads.

The actual DLL is checked for its expected assembly version and prohibited fixed references to Inventory.Changed, Character.Message and payment/refund inventory signatures. Fixtures and successful compilation do not prove real game compatibility.

## In-game checks still required

Use a copied world and disposable characters, with the same extension version on the dedicated server and two clients. Record game, BepInEx and Wanted versions.

1. Check startup, server settings sync and all 40 chest slots on existing/new boards. Confirm occupied cells prevent unsafe shrinking.
2. Trigger insufficient-payment, request, busy, success and cancellation messages. Confirm ordinary notice/chest interactions work.
3. Verify exact payment, split stacks and a custom item, count changes at minimum/maximum, and unchanged player-held contracts/chest contents.
4. Submit simultaneous requests and chest-open/take actions, including ownership changes. Verify one payment/outcome per accepted request.
5. Claim a 1,600-marble reward and count all 32 stacks plus coins/bonuses; reconnect/restart and verify persistence.
6. Reroll around dawn; confirm ordinary restocking and no repeated payouts.
7. Exercise disconnects, full-inventory refunds and ambiguous payment recovery without deleting receipt files.

MultiUserChest behaviour is preserved; no conflict has been reproduced. Full-profile/SeneaL presentation and live RPC tests remain unverified. ServerCharacters save/disconnect/rollback testing is deferred, not passed. The plugin cannot commit player, world and local journal files atomically.

## Live configuration reload

The config fixtures parse the shipped template and test preserved startup overrides, complete live saves, numeric/boolean/range/duplicate rejection, comments/encoding, invariant culture, debounce, last-good snapshots, rapid saves, truncated files and correction without restart. They do not execute the game or BepInEx itself.

In-game retest: start with no config and confirm defaults work immediately. Restart with existing custom settings and confirm preservation. While the server runs, edit cost/dimensions/chances, save, and verify the reload log, unchanged active reservations and client sync within several seconds. Save an invalid probability total or truncated file and verify the previous settings stay active; correct it and confirm recovery. Repeat with an editor that replaces files atomically. Check a closed and an open chest. Verify client-only config edits cannot change the server price.
