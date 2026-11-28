# Changelog

## 0.1.6

- Clarify that Wanted Extensions is an unofficial fan-made extension requiring Wanted 1.0.2. Put support for the original mod first and add direct extension feedback/feature-request links.
- License the original extension code and documentation under MIT, include license/attribution notices in both packages, and record deferred request-board ideas in TODO.md.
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
