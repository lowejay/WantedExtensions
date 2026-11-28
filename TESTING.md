# Validation

## Automated checks

The 0.1.9 reference-assembly build succeeded with no warnings or errors. One hundred and sixty-seven code/artifact checks passed: 160 rule, maintenance, notification, RPC-binding, inventory-signature, config-reload and server-identity checks, plus seven checks against the compiled assembly. Eighteen Python package tests passed.

```sh
dotnet run --project tests/WantedExtensions.Tests -c Release -- src/WantedExtensions/bin/Release/net48/WantedExtensions.dll 0.1.9.0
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

## Empty boards and notice-count boundaries (0.1.7)

An empty board fails the shared hover/request/payment eligibility check before inventory-cost checks or receipt creation. The board owner repeats the check before offering payment. The integer roll already clamped its results in earlier builds; 0.1.7 explicitly skips disallowed changes and adds checks at generation and transaction commit. The original runtime report has not been reproduced in Unity here.

Counts now use only valid contracts in Wanted 1.0.2's first ten physical slots, matching its Read/Count/display behaviour. Serialized entries beyond those slots cannot make an empty visible board eligible. The owner's generated payload must match the rolled count. Before committing a paid offer, the current configured maximum, minimum of one, change of at most one and actual before/after snapshot counts must all be valid. A cap lowered during an uncommitted payment can cancel/refund that offer. Already committed receipts retain their outcome even if the cap later changes.

The new fixtures cover blank/null/invalid and sparse slots, data outside the physical board, empty-board rejection, forced 100% minus/plus, a one-slot cap, all 5,500 default roll/count/cap combinations, serialized count mismatches, zero/over-cap proposals, changed caps and committed duplicate receipts. The existing 70/15/15 and 85/15 boundary checks still pass. These execute shared rules and transaction logic, not Unity, actual inventory deductions or live RPC ordering.

In-game retest with 0.1.7 on the server and clients:

1. On a new empty board or after taking its last notice, hover and Shift+Use: show the empty-board/dawn message, no paid-reroll hint, no cost check, no new receipt and no item deduction. Repeat with insufficient payment items.
2. Leave one notice and temporarily configure 0/100/0 chances: repeated successful rerolls replace it but always retain exactly one notice. With a single-notice Wanted maximum, both forced-minus and forced-plus must keep one.
3. Fill to Wanted's configured maximum (including a maximum below ten), set 0/0/100 and repeat: the count never exceeds that maximum. Restore 70/15/15 afterwards; blocked boundary outcomes keep the count unchanged rather than redistributing to the opposite outcome.
4. Exercise a normal interior count and confirm both legal additions and subtractions. Check ordinary notice taking, dawn restocking, chest contents and exact payment for successful rerolls.
5. With two clients, test a last-notice take/reroll race and a cap change during a pending purchase. Declines/cancellations must not create notices from an empty board or double-charge; normal refund/journal recovery rules still apply.

## Daily reroll quotas (0.1.8)

Both toggles default off. Every request checks the server so a stale area-owner settings snapshot cannot bypass a newly enabled cap. With both caps off, the server returns an unlimited decision without loading a quota file, and the existing payment/commit flow continues. Old configs are primed as partial startup settings, preserving price/dimensions/chances and adding disabled cap defaults through BepInEx's normal save. Complete live saves must retain the four new settings so a truncated edit cannot silently disable an active limit.

When either cap is enabled, the board owner persists a `reserving` state and asks the server for allowance before offering payment. The world-scoped server ledger serializes reservations across different boards and players. The owner verifies its normal payment/count conditions, persists a `committing` intent and obtains an idempotent quota confirmation before publishing notices. Both states hold the board lock; a reservation expires normally, while a paid confirmation remains locked for recovery. Server responses are authenticated against the connected server; reserve requests validate the current board owner and forwarded player identity/distance. This remains cooperative networking, not an anti-cheat guarantee.

Quota fixtures cover independent/default-off toggles, competing reservations, shared player usage across boards, cancellation, expiration, dawn resets, cross-dawn confirmation, changed caps, disabling/re-enabling, duplicate callbacks, production-JSON serialization/restart and missing-field rejection, deep-copy isolation before persistence, rollback and unsupported ledger data. Config fixtures cover old-file migration, independent toggles and preserving limits on invalid/incomplete live edits. These do not execute Unity, the new RPC routes, BepInEx's migration save or actual filesystem failure recovery. Packaging checks reject accidental server ledger payloads.

In-game acceptance with 0.1.8 on a dedicated server and two clients:

1. Upgrade an existing 0.1.7 config with custom price/dimensions. Confirm both daily toggles are added as false, old values survive, ordinary rerolls still work and no quota ledger is created while both remain off.
2. Enable board-only limit 1. Have two players race to reroll the same board; allow one successful payment/reroll. A second request must decline without item deduction, while a different board remains available.
3. Enable player-only limit 1. Use the same character on two boards, including simultaneous requests; allow only one success. A second player retains an independent allowance. Reconnect/restart and confirm usage persists; repeat with both caps enabled.
4. Cancel/expire a reservation or provide insufficient payment. Verify no successful quota use. Force a duplicate receipt/query after success and confirm no second count, payment or refund.
5. Cross dawn with a pending request. Confirm the success counts against the new day, or cancels/refunds if new-day allowance is reserved/full. Normal dawn restocking must not consume quota.
6. Change cap amounts or toggle settings during pending payment. Verify current caps are respected and disabled caps do not erase already recorded usage. Unlimited requests started with both caps off are not counted retroactively.
7. Disconnect/transfer area ownership during `reserving` and `committing`, then recover using the same world, server quota ledger and client receipt journal. Verify eventual single publication/payment and no stuck lock after a definitive result.
8. With backups in a disposable environment, exercise invalid/unwritable quota storage. No paid offer should be granted from unknown quota state; pending confirmations must retain receipts and recover after storage is repaired/restarted. World rollback and quota/world/player saves remain non-atomic; keep their backups together.

## Full multi-stack rewards (0.1.9)

Source inspection of Wanted 1.0.2 shows one `Inventory.AddItem(GameObject, int)` call per reward in `HandIn.Process`, despite its preflight counting multiple required stacks. The new clamping-backend regression reproduces a successful one-call 1,600-Coin insertion retaining only 999. The extension replaces exactly that call inside Wanted's hand-in; it does not globally patch inventory insertion. Every chunk is at most the prefab's runtime max stack, and both the return value and actual prefab-count increase must match.

A pre-mutation prefix captures the full inventory using runtime-bound Save/GetArray and Wanted.paid/Wanted.pouch strings. An insertion failure signals a finalizer to restore through Load, verify the saved inventory bytes match exactly, then restore the markers. A thread-local inventory guard blocks reentrant hand-ins during inventory callbacks. If API/IL binding fails after the entry guard is installed, hand-ins remain paused. If restoration fails, paid markers are not reset early; the extension pauses claims and attempts to preserve a private recovery snapshot. This protects synchronous insertion failures; it does not make world/inventory/network saves atomic or undo external mod side effects outside the chest.

Eighteen new fixtures execute the production split/verification helper against a simulated clamping inventory. They cover 1,600 Coins => 999+601, 55 units at stack limit 20, 1,600 materials at limit 50, modded limit 7, partial merges, single/exact/nonstackable/mixed rewards, insufficient room, silent truncation, false returns, exceptions, unexpected extra insertion, invalid values and integer boundaries. They do not execute the real game overload, Harmony transpiler, Save/Load or rollback finalizer in Unity. Reference compilation and these fixtures do not prove live hand-in correctness.

In-game acceptance with a copied world and disposable inventory, 0.1.9 on every client/server:

1. Confirm startup logs `Wanted reward stack protection enabled`. A paused/unsupported protection diagnostic must be resolved before claiming rewards.
2. Redeem an eligible notice paying exactly 1,600 Coins. Count all 1,600 in the chest, including a second stack of 601. Repeat with existing partial coin stacks and verify the original amount plus the entire reward.
3. Redeem a reward exceeding the installed refined-eitr/material stack limit. Verify full totals and the final partial stack; also test multiple reward types and modded stack limits. A 1,600-item reward at limit 50 must occupy 32 full stacks.
4. Test insufficient space: Wanted must leave the notice and requirements unconsumed. Clear room and redeem once. Repeat with several notices to verify full totals and no duplicate payout when the chest closes again.
5. In a controlled test setup, make an insertion fail or return an incorrect amount. Confirm the whole pre-hand-in inventory/paid state is restored and no partial batch is considered paid. An unverifiable restoration must pause claims and retain a recovery snapshot; do not use a live character/world for failure injection.
6. Reopen/reconnect/restart after successful payout and verify totals/paid IDs persist. Retest with MultiUserChest/SeneaL after the minimal profile passes. Recovery files and prior missing rewards need admin review; the extension does not automatically reissue old paid notices.
