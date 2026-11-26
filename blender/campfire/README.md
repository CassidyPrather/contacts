# Prop sources

Blender sources for the models in `Packages/net.wirenook.contacts/Models/`.
Each prop is generated from code, saved here as `.blend`, validated, exported as FBX.

| Source | Prop | Bones | Notes |
| --- | --- | --- | --- |
| `campfire.blend` | `Campfire`: ring of stones 0.70 m across, logs 0.28 m tall | `Campfire` (ground, centre of the fire), `Campfire.Flame`, `Campfire.Embers`, `Campfire.Spark`, `Campfire.Smoke` | Stands on the ground. See below |
| `match.blend` | `Match`: wooden match, 0.17 m long | `Match` (grip centre), `Match.Flame` | Held in the fist, head forward. See below |
| `skewer.blend` | `Skewer`: toasting stick, 0.50 m long, with a marshmallow | `Skewer` (grip centre), `Skewer.White`, `Skewer.Tan`, `Skewer.Golden`, `Skewer.Dark`, `Skewer.Burnt`, `Skewer.Flame` | Held in the fist, pointing forward. See below |

A part is shown or hidden by scaling its bone, so each part bone sits where its part should shrink to.

Sides: forward is Blender -Y and up is +Z, so the wearer's left is Blender +X. Unity mirrors X on import: a point at Blender (x, y, z) is at Unity (-x, z, -y).

All three props use the one material, `wirenook`. Flames, embers and sparks are emissive swatches on it. Nothing here is in `wirenook-glow`: a second material would cost the avatar a slot.

## Campfire

- The root carries what is there unlit: eight stones, a patch of ash, and four split logs leaned into a cone. The logs' feet dip 0.01 m below the ground. Top of the logs: 0.278 m up.
- `Campfire.Flame`: a yellow heart in a ring of five orange tongues with red tips, 0.50 m tall and 0.29 m wide. Bone on the fire's axis 0.06 m up, at the flame's foot: scaled from 0 to 1 the fire grows out of the logs, to 0.56 m above the ground. The foot of each tongue is open, and hidden by the logs and stones from any eye above the ground.
- `Campfire.Embers`: six coals, four in the gaps between the logs' feet and two under the cone. Bone on the axis 0.05 m up, level with their tops.
- `Campfire.Spark`: a twelve-spiked star with a white heart and six loose sparks, 0.22 m across and 0.26 m tall. Bone at its centre, on the axis 0.20 m up. It sits in the top of the cone of logs, so most of its heart is hidden and the spikes show.
- `Campfire.Smoke`: three puffs, each larger than the one below, from 0.30 m to 0.75 m up. Bone on the axis 0.30 m up, at the foot of the column.

## Match

- The stick runs from 0.030 m behind the grip centre to the head; the tip of the head is 0.140 m ahead of the grip centre.
- The head is `orange`. The palette has no red that is not emissive, and an unlit match should not glow.
- `Match.Flame`: one flame standing up from the head, its tip 0.062 m above the stick's axis. Bone at the centre of the head, 0.124 m ahead of the grip centre.

## Skewer

- The stick runs from 0.040 m behind the grip centre to 0.460 m ahead of it. It is a twig: on the line through the grip centre at the grip and from 0.385 m on, up to 0.011 m off it between.
- The marshmallow is 0.045 m long and 0.050 m across its corners (0.046 m across its flats), on the stick, centre 0.430 m ahead of the grip centre. The stick's tip shows 0.0075 m past it.
- Five marshmallows share that place, one for each stage of toasting. Each has its bone at the marshmallow's centre. Show exactly one.
  - `Skewer.White`: untouched.
  - `Skewer.Tan`: white with a `brass` band round its middle.
  - `Skewer.Golden`: `brass` with `wood` edges.
  - `Skewer.Dark`: `wood-dark`, patched with `wood` and `soot`.
  - `Skewer.Burnt`: black, 85% of the size, out of shape, with one ember (emissive) on its upper left as the wearer sees it.
- `Skewer.Flame`: a flame standing on top of the marshmallow, its tip 0.085 m above the stick's axis: 0.060 m above the top of a whole marshmallow. Bone at the marshmallow's centre. Its foot is inside every one of the five, the burnt one included.

## Rebuild

Needs Blender 5.0 and `wirenook-assets` cloned beside this repo (shared kit: `../wirenook-assets/tools/blender/wirenook_props.py`).

```sh
blender -b --python blender/campfire/build_props.py                       # all props
blender -b --python blender/campfire/build_props.py -- --only campfire    # one prop
blender -b --python blender/campfire/build_props.py -- --previews DIR     # also render a preview sheet per prop
blender -b --python blender/campfire/preview_states.py -- DIR [STEM ...]  # the props posed as Unity poses them
```

Exit code 1 and no FBX written if a prop breaks the contract.

The build's own preview shows every part at once: a campfire burning, sparking and smoking together, five marshmallows in one place. `preview_states.py` reads the saved `.blend` files and renders the campfire unlit, catching, lit, dying and doused, the flame growing, the match unlit and lit, and each marshmallow alone.

Never delete an `.fbx` to force a rebuild. The build replaces each one in a single step; a running Unity that sees a model missing deletes its `.meta`, and prefabs lose the GUID they reference.

## Editing by hand

Fine, as long as the contract holds. Edit the `.blend`, then:

```sh
blender -b --python blender/campfire/export.py -- blender/campfire/campfire.blend
```

Same validation as the build. Note `build_props.py` regenerates the `.blend` from code and overwrites hand edits; move lasting changes into the code, or stop rebuilding that prop.

## Contract

Unity depends on all of this; `wirenook_props.validate` enforces it.

- Objects: armature `<Prop>Rig`, mesh `<Prop>` parented to it, one Armature modifier, no others. Transforms applied, metres.
- Bones: root `<Prop>` at origin (hold point, or the ground under the campfire), children `<Prop>.<Part>` as in the table. All point along +Z, no roll.
- Axes: forward is Blender -Y, up is +Z. Exported so Unity sees forward +Z, up +Y, no rotation or scale on any object or bone.
- Skinning: every vertex weight 1.0 on exactly one bone. Unity hides a part by scaling its bone to zero.
- Colour: one UV layer, `UVMap`. All loops of a face on one swatch centre of `wirenook-palette.png` (names in `wirenook-palette.json`).
- Materials: `wirenook` only, emissive swatches included.
- Triangle budget per prop: see `PropSpec` in `build_props.py`.
- Style: <https://wirenook.net/style/>. No flowers, no goth, nothing that reads as a real weapon.
