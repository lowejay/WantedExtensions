# Changelog

## 0.1.9

- Fix multi-stack Wanted rewards being truncated by a single prefab-insertion call. Split only Wanted's reward call into bounded additions using the current item stack limit: 1,600 Coins becomes 999 + 601.
- Verify the actual inventory increase after every addition. Abort instead of treating partial insertion, false success or a runtime insertion error as full payment.
- Checkpoint the chest and Wanted's paid/pouch markers before hand-in. On an insertion failure, restore and verify the entire inventory before restoring paid markers. Pause claims if protection is unsupported or restoration cannot be verified; preserve a private recovery snapshot on restore failure.
- Guard against reentrant hand-ins during inventory callbacks. Preserve Wanted's eligibility, capacity checks, notice IDs and normal reward generation; other Inventory.AddItem callers are not patched.
- Add clamping-backend regressions for coins, small stacks, materials, modded limits, partial stacks, mixed rewards and failure detection. Historical losses are not automatically compensated. Live verification remains pending.

## 0.1.8

- Add independent, server-controlled daily board and player limits, both disabled by default. Optional amounts default to five per board and three per character; accept 1–1000.
- Share each character's limit across all boards in the world. Use the in-game day/dawn clock, preserve usage across reconnects/restarts, and leave normal dawn restocking uncounted.
- Reserve allowance on the server before payment, confirm successful usage before publishing limited rerolls, and release failed/cancelled reservations. Recheck caps at confirmation, including live edits and requests crossing dawn; keep retries idempotent.
- Store usage in a separate world-scoped server ledger. Invalid/unavailable storage does not silently reset limits; pending paid confirmations retain their receipts and board lock for recovery.
- Migrate existing configs with both new toggles off and preserve existing values. Show enabled caps in the board hover text; keep every client/server on 0.1.8.
- Add quota concurrency, serialization, reset, cancellation, cap-change and migration fixtures. Live dedicated-server/Unity validation remains pending.

## 0.1.7

- Decline empty-board rerolls immediately in the hover/request/payment checks, before checking inventory cost or creating a receipt. Keep the board-owner rejection as well.
- Explicitly skip minus outcomes at one notice and plus outcomes at Wanted's configured maximum. Blocked outcomes keep the count unchanged; default boundary chances remain 85% unchanged / 15% allowed change.
- Count only valid contracts within Wanted's ten physical slots, matching its board display; ignore empty, invalid or out-of-range saved slots.
- Validate generated notice counts before offering payment, and recheck the actual snapshots, one-notice change and current cap before committing. Invalid or stale paid offers use the existing cancellation/refund path; completed purchases stay idempotent.
- Add count/transaction regression checks, including all 5,500 default roll/count/cap combinations and forced 100% minus/plus settings. In-game verification remains pending.

## 0.1.6

- Clarify that Wanted Extensions is an unofficial fan-made extension requiring Wanted 1.0.2. Put support for the original mod first and add direct extension feedback/feature-request links.
- License the original extension code and documentation under MIT, include license/attribution notices in both packages, with clear license scope.
- Add the Wanted Extensions logo, a clearer installation/configuration guide and an optional Ko-fi support link. Refresh the package description.
- Add optional SeneaL UI chest-preview compatibility. Aiming at Wanted's wood or notices suppresses the preview; aiming at the attached chest retains SeneaL's normal preview and access checks.
- Detect SeneaL without requiring or bundling it. Unsupported preview APIs or adapter failures warn and retain the original UI behaviour without disabling rerolls or chest capacity.
- Preserve Wanted's root Container and collider hierarchy, hand-in processing and chest ownership. The uploaded SeneaL UI 1.2.10 code uses an ancestor Container lookup; the reason the user's earlier installation differed has not been established.
- Actual in-game verification of the preview fix remains pending.

## 0.1.5

- Fix `MethodAccessException` from `ZRoutedRpc.GetServerPeerID()` during dedicated-server settings sync. Remove the direct private-method binding from both requests and reply authentication.
- Resolve the connected server peer through runtime-resolved `ZNet.GetServerPeer` and safely read its UID, tolerating visibility changes; preserve validation that incoming settings come from that peer.
- Wait without broadcasting while the connection has no valid server peer, and clear stale settings when the peer changes. Throttle identical settings-sync failures while continuing retries.
- Add peer identity, reconnect, null/zero ID, visibility and compiled-DLL regression checks. Existing config, receipts and plugin identity are preserved.
- In-game verification of the corrected version remains pending.

## 0.1.4

- Add validated live reload of the server config on the main thread. Stable edits apply without restarting, and clients receive accepted settings through the existing sync.
- Preserve the last valid running settings on incomplete, invalid or unreadable saves; log the reason and recover when corrected. Pending rerolls retain their original quoted price.
- Generate fresh defaults once and preserve existing config values. Include an optional `.cfg.example` beside the plugin for pre-launch setup; never bundle an active config that could overwrite user settings.
- Add config parsing, defaults, debounce, invalid-save and recovery tests. Actual in-game validation of this version remains pending.

## 0.1.3

- Detect the chest-open response actually registered on the board instead of assuming an older reply name.
- Bind supported inventory payment/refund signatures at runtime, including optional trailing arguments; block unsupported new payments with diagnostics.
- Preserve MultiUserChest behaviour. ServerCharacters persistence testing remains deferred.
- 52 automated checks pass. In-game validation of this version remains pending.

## 0.1.2

- Resolve loaded notification signatures and isolate HUD failures from payment handling.

## 0.1.1

- Remove an incompatible inventory-notification call and separate chest/payment failures from server-settings sync.

## 0.1.0

- Initial experimental chest-capacity and paid-reroll implementation.
