# Wanted Extensions TODO

These ideas are deferred and are not included in version 0.1.6. This is a planning list, not a release schedule. Suggestions and feedback are welcome through [GitHub Issues](https://github.com/lowejay/WantedExtensions/issues).

## Player-posted requests and commissions

- [ ] Decide whether requests generate work for a chosen reward, invite deliveries from other players, or support both as separate modes.
- [ ] Design a request screen with the item, quantity, requirements and reward shown before confirmation.
- [ ] Establish approved item values, optional recipe/production estimates and admin overrides; do not assign cheap default prices to unknown modded items.
- [ ] Evaluate a premium for choosing a guaranteed reward, with configurable fees or completion bonds if useful.
- [ ] Check progression, objective availability, reasonable objective counts and chest capacity using installed stack sizes and Wanted's hand-in rules.
- [ ] Add configurable quantity/value limits, active-request limits and posting cooldowns; distinguish unsupported requests from expensive but valid ones.
- [ ] Consider staged projects for large requests, such as 500 refined eitr. Price the complete project consistently so splitting it into stages does not bypass pricing rules.
- [ ] Keep quotes stable to avoid repeatedly generating easier work for the same reward.
- [ ] Persist requester ownership, agreed requirements, progress and completion/refund records. Define cancellation, disconnect and restart behaviour.
- [ ] Protect custom notices from paid rerolls and account for board slots while preserving normal dawn restocking.
- [ ] If player-to-player orders are added, design funded rewards, delivery ownership and recovery before publishing them.
- [ ] Treat demand-based pricing and shared group progress as later possibilities, after the basic system is balanced.

## Biome and item filters

- [ ] Add configurable biome-tier filters for objectives and reward pools.
- [ ] Allow individual creature/item exclusions.
- [ ] Handle tier fallback and empty eligible pools explicitly.
- [ ] Preserve held contracts and define how optional refreshing affects untaken notices.

## Compatibility and validation

- [ ] Complete in-game SeneaL preview checks for 0.1.6 and the dedicated-server/two-client acceptance checks in [TESTING.md](TESTING.md).
- [ ] Keep ServerCharacters persistence/rollback testing deferred until a suitable test is available.
- [ ] Investigate other chest-preview integrations when reproducible issues are reported.
- [ ] Consider matching extension/protocol version checks at login and admin receipt inspection/recovery tools.
