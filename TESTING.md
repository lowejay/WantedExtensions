# Validation

## Automated checks

The 0.1.3 reference-assembly build succeeded with no warnings or errors. Fifty-two code/artifact checks passed: 48 rule, maintenance, notification, RPC-binding and inventory-signature checks, plus four checks against the compiled assembly. Seventeen Python package tests passed.

```sh
dotnet run --project tests/WantedExtensions.Tests -c Release -- src/WantedExtensions/bin/Release/net48/WantedExtensions.dll 0.1.3.0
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
