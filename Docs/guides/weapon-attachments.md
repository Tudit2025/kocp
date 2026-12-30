# Static weapon attachments

The HK416 holographic sight demonstrates a static authored loadout. Installation,
removal and replacement at runtime are not supported. Follow the
[weapon integration contract](../standards/weapon-game-integration-standard.md) and
[project organization standard](../standards/asset-maintenance.md).

## Example and authoring

- Run `Assets/Game/WeaponAttachments/Holographic/HolographicComparison.unity` to
  compare weapons with and without attachments. Buttons select the weapon shown
  in the bottom HUD.
- Use `Tools > KOCP > Weapons > Attachment Loadout Preview` to inspect attachment
  icons, types, tags, modifiers and the composed weapon HUD.
- Use `HolographicPlayer.prefab`, or assign `HolographicCatalog.asset` to an existing
  player and select `hka`.
- `Create Holographic Attachment Example` creates missing example assets and
  preserves existing assets. Save the current scene before generating the example.

## Data and behavior

`WeaponDefinition.attachmentSlots` stores slot IDs, types, preset attachments,
model-relative mount paths and offsets, and normalized HUD rectangles. An empty
mount path denotes the weapon root. Models and HUD images are optional.

`WeaponAttachmentDefinition` stores type, tags, modifiers and two independent HUDs:

- `displayHud` is drawn by `WeaponAttachmentLoadoutHud.Draw` in the loadout view;
  it is not registered with the gameplay HUD.
- `weaponHud` is read by the HUD adapter and overlaid within the scaled weapon
  image using the slot's `hudRect`. The loadout image is not a fallback. Rectangle
  coordinates originate at the top left.

At initialization, `WeaponState.BaseDefinition` retains the source configuration.
With attachments, `Definition` is a modified private copy; without attachments, it
uses the source configuration. Firing, spread and reload read `Definition` through
the existing implementation. Held and back-carried models both support attachments.

Modifier order is `(base + sum of flat additions) * (1 + sum of percentages) *
product of independent multipliers`. A percentage of `0.2` means +20%. Capacity is
rounded at the end. Invalid numbers, duplicate slots, incompatible types, missing
model mounts and invalid resolved parameters raise configuration errors rather
than silently clamping values.

The holographic example multiplies aimed spread by 0.8 and spread recovery by 1.15;
damage and capacity remain unchanged. Its model is prototype geometry, with a
front-facing loadout icon and a separate side-facing weapon overlay.

Weapon systems and standalone states implement `IDisposable`; their creators own
disposal. `GameWeaponController` disposes its system on destruction. Presets cannot
be changed dynamically after initialization. The holographic variant retains the
`hka` identity for animation and icons, using a separate directory and replacement
catalog. Do not place both variants with the same ID into one catalog.

## Verification and limitations

`WeaponAttachmentTests` covers resolved parameters, source-asset isolation,
modifier ordering, capacity and reload, attachments without models, independent
HUDs, positioning/scaling, invalid configuration, firing resolution and character
disposal. Run fresh focused tests in an isolated project:

```powershell
& Tools/Architecture/test.ps1 -Stage Temp/AttachmentValidation -TestFilter 'Kocp.WeaponGameplay.Tests.WeaponAttachmentTests'
```

Inspect both comparison weapons and both HUD contexts in Unity when changing
models, mount offsets or icons. Automated test results do not establish visual
acceptance; historical pass counts are not current validation.
