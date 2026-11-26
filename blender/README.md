# Prop sources

Blender sources for the models in `Packages/net.wirenook.contacts/Models/`.
Each prop is generated from code, saved here as `.blend`, validated, exported as FBX.

| Source | Prop | Bones | Notes |
| --- | --- | --- | --- |
| `tester.blend` | `Tester`: contact tester, 0.335 m long without a head | `Tester` (grip centre), `Tester.Flash`, `Tester.Head<Kind>` x 9, `Tester.Pip1`..`Pip6`, `Tester.Dial` | Held by the grip, pointing forward. See below |
| `shots.blend` | `Shot`: what the tester launches | `Shot` (no faces), `Shot.Dart`, `Shot.Floater`, `Shot.Lob`, `Shot.Impact` | All four at the origin: Unity makes one rigid mesh of each bone. Solid material only |
| `shield.blend` | `Shield`: plank shield, 0.55 m across | `Shield` (strap centre), `Shield.Disc`, `Shield.Scorch1`..`3`, `Shield.Flame`, `Shield.Ash`, `Shield.Clonk` | Worn on the back of the left hand, face up, planks running forward. See below |
| `range.blend` | `Range`: target stand, 1.8 m wide, 1.79 m tall | `Range` (ground, centre), `Range.Still`, `Range.Mover`, `Range.StillPop`, `Range.MoverPop` | Targets face forward. See below |
| `pouch.blend` | `Pouch`: ammunition pouch, 0.14 m tall, 0.21 m with what pokes out | `Pouch` (centre of the back face) | Worn at the right hip. Back face on the plane through the hold point, body to the wearer's right, opening up |

A part is shown or hidden by scaling its bone, so each part bone sits where its part should shrink to.

Sides: forward is Blender -Y and up is +Z, so the wearer's left is Blender +X. Unity mirrors X on import: a point at Blender (x, y, z) is at Unity (-x, z, -y).

## Tester

- Barrel axis 0.085 m above the grip centre. Muzzle centre: 0.210 m forward on that axis, in the plane of the muzzle's mouth.
- `Tester.Flash` and all nine heads have their bone at the muzzle centre. Heads: `HeadFire` (burner and flame), `HeadIce` (crystals), `HeadWater` (tap and drop), `HeadWind` (pinwheel), `HeadBonk` (boxing glove on a spring), `HeadPoke` (party hat), `HeadSnack` (carrot on a fork), `HeadBrush` (hairbrush, bristles down), `HeadDye` (paint roller). Each plugs into the muzzle's cup and reaches 0.07 to 0.15 m past the mouth.
- `Tester.Flash` is the only part in `wirenook-glow`.
- Pips: on the hopper's sloped back, each bone at its pip's centre. Seen from behind, `Pip1` `Pip2` `Pip3` are the top row from left to right and `Pip4` `Pip5` `Pip6` the bottom row. A grey socket stays where a pip is hidden.
- `Tester.Dial`: on the wearer's left side, bone on the dial's axis where it meets its plate. It turns about the left-right axis. Nine ticks on the plate, 40 degrees apart; the pointer is on the top tick at rest.

## Shield

- The root carries only the hand strap. The disc (planks, rim, boss) is `Shield.Disc`, so it can be scaled away while `Shield.Ash` is shown.
- Face: 0.050 m above the strap centre. `Disc`, `Scorch3`, `Flame`, `Ash` and `Clonk` have their bone at the centre of the face; `Scorch1` and `Scorch2` at the centre of their own patch.
- The scorch patches are stages, meant to be left on as the next appears: a palm's worth, half the face, nearly all of it. Each lies over the one before.
- `Shield.Flame`: six flames along the forward edge, in glow swatches on the solid material.
- `Shield.Ash`: charcoal, flakes, three embers and the fallen boss, 0.02 m below the face.
- `Shield.Clonk` is the only part in `wirenook-glow`.

## Range

- Root on the ground: two feet, the rail, a block at each end, the still target's post with its hinge pin, and a pennant.
- Both targets face forward (Blender -Y, Unity +Z): stand in front of the stand to shoot at it. The still target's post is at the stand's own left end (Blender +X, Unity -X), which is on the right as seen by someone facing it.
- `Range.Still`: the bullseye bunny, 0.42 m across, centre 1.30 m up. Bone at the hinge on top of the post, 1.07 m up. Turning the bone about the left-right axis tips the target over its post; backwards is a negative angle about X, in Blender and in Unity alike.
- `Range.Mover`: a carrot board on a trolley. Bone on top of the rail (0.13 m up) at the middle. The trolley can slide 0.648 m either way before it meets an end block.
- `Range.StillPop`, `Range.MoverPop`: the only parts in `wirenook-glow`, each bone at the middle of its target's face. `MoverPop` is modelled where the mover rests.

## Rebuild

Needs Blender 5.0 and `wirenook-assets` cloned beside this repo (shared kit: `../wirenook-assets/tools/blender/wirenook_props.py`).

```sh
blender -b --python blender/build_props.py                      # all props
blender -b --python blender/build_props.py -- --only tester   # one prop
blender -b --python blender/build_props.py -- --previews DIR     # also render a preview sheet per prop
blender -b --python blender/preview_states.py -- DIR [STEM ...]  # the props posed as Unity poses them
```

Exit code 1 and no FBX written if a prop breaks the contract.

The build's own preview shows every part at once: nine heads in one muzzle, a shield whole, burning and burnt. `preview_states.py` reads the saved `.blend` files and renders each head alone, the shield's stages, the targets knocked over, and so on.

Never delete an `.fbx` to force a rebuild. The build replaces each one in a single step; a running Unity that sees a model missing deletes its `.meta`, and prefabs lose the GUID they reference.

## Editing by hand

Fine, as long as the contract holds. Edit the `.blend`, then:

```sh
blender -b --python blender/export.py -- blender/tester.blend
```

Same validation as the build. Note `build_props.py` regenerates the `.blend` from code and overwrites hand edits; move lasting changes into the code, or stop rebuilding that prop.

## Contract

Unity depends on all of this; `wirenook_props.validate` enforces it.

- Objects: armature `<Prop>Rig`, mesh `<Prop>` parented to it, one Armature modifier, no others. Transforms applied, metres.
- Bones: root `<Prop>` at origin (hold point), children `<Prop>.<Part>` as in the table. All point along +Z, no roll.
- Axes: forward is Blender -Y, up is +Z. Exported so Unity sees forward +Z, up +Y, no rotation or scale on any object or bone.
- Skinning: every vertex weight 1.0 on exactly one bone. Unity hides a part by scaling its bone to zero.
- Colour: one UV layer, `UVMap`. All loops of a face on one swatch centre of `wirenook-palette.png` (names in `wirenook-palette.json`).
- Materials: `wirenook` for solid parts, emissive swatches included. `wirenook-glow` only for light (the flash, the clonk, the pops), emissive swatches only.
- Triangle budget per prop: see `PropSpec` in `build_props.py`.
- `Shot` has no faces of its own. The FBX still carries its bone and an empty skin cluster for it.
- Style: <https://wirenook.net/style/>. No flowers, no goth, nothing that reads as a real weapon.
