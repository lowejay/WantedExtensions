# Changelog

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
