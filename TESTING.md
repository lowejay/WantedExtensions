# Validation

## Automated checks

The 0.1.6 reference-assembly build succeeded with no warnings or errors. Eighty-nine code/artifact checks passed: 82 rule, maintenance, notification, RPC-binding, inventory-signature, config-reload and server-identity checks, plus seven checks against the compiled assembly. Eighteen Python package tests passed.

```sh
dotnet run --project tests/WantedExtensions.Tests -c Release -- src/WantedExtensions/bin/Release/net48/WantedExtensions.dll 0.1.6.0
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

## Server settings sync regression (0.1.5)

The new binary check was first run against the 0.1.4 DLL and failed as expected on its compiled reference to the inaccessible ZRoutedRpc.GetServerPeerID method. The replacement has no such reference. Peer fixtures verify request targeting, current-server sender checks, rejection of unrelated/old/zero IDs, absent sessions, reconnects, UID visibility and unsupported API shapes. They do not execute ZNet or a real network connection.

Retest with 0.1.5 on the dedicated server and clients: preserve existing configs and receipt journals, restart, and confirm the loaded version. Connect a client, allow a settings sync, and verify the MethodAccessException stops and the board no longer waits for settings. Check the server's cost in the hover text, then one insufficient-payment attempt and one successful reroll. Reconnect and repeat the settings check; change a live server setting and confirm it syncs. A missing server mod/config must not grant local client authority.

## SeneaL preview compatibility (0.1.6)

Static inspection of the supplied SeneaL UI **1.2.10** DLL shows `HoverView.Tick` selecting the nearest ancestor `Container`, then checking it through private static `Boolean Previewable(Container)`. Wanted 1.0.2 retains its Container on the board root; the wooden colliders have BoardFace and papers have NoticePaper. The optional prefix checks the current hovered object, the same board container and the nearest Hoverable. Only BoardFace/NoticePaper suppress preview. An actual chest or unrelated container continues through SeneaL's existing access checks. No container, collider or inventory is moved or replaced. The cause of the earlier different behaviour has not been established by comparing code alone.

The extension compiles without references to SeneaL DLLs; BepInEx's SeneaL dependency is optional. Missing or unsupported SeneaL APIs skip the integration with a diagnostic. An adapter exception logs once and falls back to SeneaL's original behaviour. Other preview plugins are outside this fix's scope. Uploaded DLLs are local inspection inputs only and are not in the source repository or packages.

In-game acceptance is still required; automated checks do not execute Unity, Harmony's SeneaL patch or the rendered preview:

1. With Wanted 1.0.2, SeneaL UI 1.2.10/API 1.2.0 and extension 0.1.6, confirm the log reports SeneaL chest preview compatibility enabled.
2. On an existing and a newly placed board, hover its wood/posts/roof and occupied notices: retain their text and reroll hint, with no chest grid. Move between these surfaces and the attached chest repeatedly to check cached previews clear.
3. Hover the attached chest: its contents still preview. Confirm an ordinary chest still previews, and restricted chests keep their access checks. Turning off SeneaL's preview must still work.
4. Take a notice, reroll from the wood, open/close the chest and complete a contract. Verify the reward and hand-in flow and all expanded slots remain intact.
5. Launch a profile without SeneaL: extension startup, settings, rerolls and chest capacity must work without a missing-dependency error. Dedicated servers do not need SeneaL.
