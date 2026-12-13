# Reanim runtime (Godot C#)

Runtime loader/player for the asset-pipeline `.reanim` JSON. No game data is
stored in this repository; assets are read from a configurable root at runtime.

## Files

- `ReanimModel.cs` - resolved track/frame, animation, texture and definition models.
- `ReanimDefinitionLoader.cs` - `System.Text.Json` loader. Missing transform
  fields inherit the previous frame (the compiled `-10000` placeholder has
  already been omitted by the exporter); every track is resolved onto the
  shared timeline.
- `ReanimAssetLibrary.cs` - asset-root discovery, JSON/PNG lookup, raw texture
  loading (`Image.LoadFromFile` -> `ImageTexture`), optional `cels.json`.
  Also reads an AssetForge bundle `manifest.json` (`characters[].name` ->
  `characters[].json`, `imagePathTemplate` such as `textures/{rel}`); in that
  bundle `PeaShooter` points at `PeaShooterSingle.json`.
- `ReanimPlayer.cs` - one reanim instance as a custom `_Draw()` CanvasItem:
  fps/span/loop/interpolation, per-track alpha/scale/rotation/shear (kx != ky),
  top-left-anchored quads, cel source rects, z order, attach-track query.
- `ReanimActor.cs` - composite characters and animation switching.

## Usage

```csharp
var assets = new ReanimAssetLibrary(
    ReanimAssetLocator.ResolveRoot(null, "PeaShooter", "SunFlower", "Wallnut", "Zombie"));
var actor = new ReanimActor();
AddChild(actor);
actor.Configure(ReanimActorKind.PeaShooter, assets); // default: PeaShooterSingle, body + head
actor.PlayIdle();
// actor.PlayBody("anim_idle"); actor.PlayHead("anim_head_idle");
// actor.PlayShoot(); actor.PlayWalk();
Vector2 stem = actor.GetBodyTrackPointGlobal("anim_stem");
```

PeaShooter is two `ReanimPlayer` instances sharing one definition: body plays
`anim_idle`, head plays `anim_head_idle`, and the head receives
`anim_stem`'s attach overlay (current transform * inverse(base pose)) every
frame. Zombie is a single instance with flag/screendoor/cone/bucket/pool/
tongue/mustache accessory tracks hidden.

## Asset root

Priority: `--asset-root=...` > `PVZ_REANIM_ASSET_ROOT` >
`res://assets_local/generated/reanim_test` (if it has all four definitions or
an AssetForge bundle manifest) > `res://assets_local/generated/reanim_runtime`.
Both are gitignored.

## Known limitations

- Cel columns default to 1; `f > 0` needs an optional `cels.json`
  (`{"IMAGE_SYMBOL": 2}`) beside the definitions. All four test characters use
  single-cel images.
- Text/font tracks are parsed but not rendered (not used by the four test
  characters).
- Frame selection follows the engine: image/cel index comes from the frame
  before the fractional time; x/y/kx/ky/sx/sy/alpha are linearly interpolated.
- The image anchor is the **top-left** of the (cel) image, matching the retail
  game. Earlier center-anchor previews were wrong (head/mouth/stem gaps).
- Rendering uses `DrawTextureRectRegion` under
  `DrawSetTransformMatrix`, which preserves the PvZ shear matrix and UVs.
