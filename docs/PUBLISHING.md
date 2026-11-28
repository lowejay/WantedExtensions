# Publishing and updates

## Create the upload ZIP

Build the Release DLL using the reference paths in README.md, then run:

```sh
python tools/package_thunderstore.py
python tools/package_thunderstore.py --check artifacts/WantedExtensions-0.1.9-thunderstore.zip
```

The builder runs code/artifact checks, validates the manifest/project/plugin versions and creates a ZIP with these root files:

```text
manifest.json
README.md
icon.png
CHANGELOG.md
LICENSE
NOTICE.md
plugins/WantedExtensions/WantedExtensions.dll
plugins/WantedExtensions/WantedExtensions.pdb
plugins/WantedExtensions/friends.valheim.wantedextensions.cfg.example
```

Use this ZIP for Thunderstore. GitHub's automatic source archive and the manual-install ZIP are not Thunderstore packages. Only the reviewed default `.cfg.example` is included; never bundle an active user config, receipts, daily-limit ledgers, reward recovery snapshots, game DLLs or third-party runtime DLLs. The example lives beside the plugin to avoid overwriting existing settings on install/update.

## Metadata

Edit thunderstore/manifest.json. Keep WantedExtensions as the package name and use a numeric Major.Minor.Patch version matching PluginVersion and the project Version. Set website_url to the real source/support repository URL, or leave it blank. Select the author team/namespace in Thunderstore's upload UI.

Dependencies are BepInExPack, Wanted 1.0.2 and the shared JsonDotNET runtime package. No optional profile mods are required. Dependency existence, team permissions and name/version availability are checked by the live service; local checks cannot establish them.

The public README discloses experimental status and AI assistance. Follow the Valheim community's current rules and select appropriate available categories. The extension's original code and documentation use the MIT License. Include LICENSE and NOTICE.md in both distributions; preserve the distinction between the extension's license and Wanted/external dependencies or artwork. Keep the original Wanted support links before the extension's donation link, and retain the fan-made/non-endorsement statement.

## Upload

1. Sign into Thunderstore and select the Valheim community and your author team.
2. Upload the generated Thunderstore ZIP. Review the rendered README/icon, dependencies and repository link.
3. Publish only after checking those details and the validation scope in TESTING.md.
4. Install into a disposable manager profile first. Remove any duplicate manual extension DLL/PDB; preserve existing configuration and receipt journals. Install the same version on every client and the server.

See the [official package guide](https://wiki.thunderstore.io/mods/creating-a-package). A GitHub push or release does not automatically upload to Thunderstore. No automatic publishing workflow or token is configured.

## New versions

Keep the same team, package name and plugin GUID. Update PluginVersion, the csproj Version, manifest version_number and changelog, then build/test/upload a higher version. A published namespace/name/version cannot be replaced by uploading it again.

Gale discovers Thunderstore versions; automatic installation depends on profile settings. The dedicated server needs a separate update/restart. Coordinate versions, and keep Wanted at the supported 1.0.2 until later releases are reviewed.
