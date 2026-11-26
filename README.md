# Wirenook Contacts

VRChat's standard contact tags, put to use on an avatar: something that
reacts to each of them, a hand tool that emits each of them and launches
things, a shield that burns, and targets to set down.

Package: `net.wirenook.contacts`. Needs the VRChat Avatars SDK 3.10.6 or
newer, [Modular Avatar](https://modular-avatar.nadena.dev/),
[`net.wirenook.assets`](https://github.com/CassidyPrather/wirenook-assets)
and [`net.wirenook.world-sync`](https://github.com/CassidyPrather/world-sync).

## The tags

VRChat documents a set of
[built-in contact tags](https://creators.vrchat.com/common-components/contacts/built-in-contact-tags/).
The body-part ones (`Head`, `Hand`, `Finger` and so on) it puts on every
avatar itself. The "object trait" ones it does nothing with: they are a
standard, there so that one person's avatar or world can act on another's
without the two having met. This package uses all nineteen of those:

| Tag | Emitted by | Reacted to by |
| --- | --- | --- |
| `Fire`, `Hot` | Tester, fire head | Reactions (HOT!, toasty), shield (burns) |
| `Cold`, `Freezer` | Tester, ice head | Reactions (BRR, frosty) |
| `Water`, `Wet` | Tester, water head; the floater | Reactions (SPLASH, soaked), shield (washes clean) |
| `Wind` | Tester, wind head | Reactions (WHOOSH) |
| `Damage`, `DamageBlunt` | Tester, glove head; the lob | Reactions (BONK), shield (clonk), targets |
| `Damage`, `DamageSharp` | Tester, pointy head; the dart | Reactions (POKE!), shield, targets |
| `Weapon` | Tester, glove and pointy heads | Reactions (OUCH), shield, targets |
| `Projectile` | The dart, the floater, the lob | Reactions (OUCH), shield, targets |
| `Shield` | The shield | |
| `Ammunition` | The pouch | The tester's hopper |
| `Consumable`, `ConsumableFood` | Tester, snack head | Reactions (YUM) |
| `ConsumableDrink` | Tester, water head | Reactions (YUM) |
| `Brush` | Tester, brush head | Reactions (SOFT) |
| `Dye` | Tester, paint roller head | Reactions (SPLAT) |

Tags are case-sensitive; `ContactsBuild.Tags` has them as VRChat spells
them. Everything here is a toy: scuffs, bursts and noises, nothing worse.

## What is in it

Drag a prefab onto an avatar; Modular Avatar adds its menu entry,
parameters and animator at build time. `Wirenook Contacts` puts all four
behind one "Contacts" menu entry, which makes one avatar that two people
can clone to try both halves of every test.

| Prefab | What it does | Synced bits | Rank cost |
| --- | --- | --- | --- |
| `Wirenook Contact Reactions` | A comic burst with a word beside your head, and a sound, when something with one of the traits touches you. Heat, cold and water stick as a badge until another undoes them. | 0 | 2 contacts, 1 audio source, about 1,300 triangles |
| `Wirenook Contact Tester` | A hand tool with nine heads, each emitting one trait by touch, that also fires a dart, a floater and a lob from a hopper of six. With a pouch of ammunition for your hip. | 26 | 16 contacts, 1 raycast, 6 constraints, 4 meshes with a material slot each, 1 audio source |
| `Wirenook Burning Shield` | A wooden shield on the back of your left hand that chars under fire, burns to ash and grows back, washes clean under water and clonks when struck. | 1 | 2 contacts, 1 audio source |
| `Wirenook Target Range` | A stand to leave in the world, with a bullseye and a target that rides a rail. Each tips over when hit. | 67 | 2 contacts (and 6 local ones), 4 meshes with a material slot each, 7 constraints, 1 audio source |

The audio sources are marked as shareable, so an avatar built with
`net.wirenook.assets` carries one for the reactions, the tester and the
shield together; the range keeps its own, because it stands in the world.

### Reactions

Two receivers do all of it, a capsule round the body and a ball at the
head. Each lists its tags and asks VRChat for a bool per tag
(`advancedParameters`: `WN/Touch_CollisionTag_Fire` and so on), so one
receiver tells fire from water. They are not local-only: every viewer's
client evaluates them itself, which is why nothing is synced. Two people
can disagree for a moment about a touch that only just reached.

| Touching | Burst | Sound | Sticks as |
| --- | --- | --- | --- |
| `Fire`, `Hot` | HOT! | sizzle | Toasty (a flame badge, 12 s) after 1.5 s of it |
| `Freezer`, `Cold` | BRR | frost | Frosty (a snowflake, 12 s) after 1.5 s |
| `Water`, `Wet` | SPLASH | splash | Soaked (a drop, 8 s) at once |
| `Wind` | WHOOSH | whoosh | |
| `DamageBlunt` | BONK | bonk | |
| `DamageSharp` | POKE! | boing | |
| `Projectile`, `Damage`, `Weapon` | OUCH | bonk | |
| `Dye` | SPLAT | splash | |
| `ConsumableFood`, `ConsumableDrink`, `Consumable` (head) | YUM | collect | |
| `Brush` (head) | SOFT | chime | |

What sticks, one thing at a time, and each undoes another: water puts a
toasty avatar out and leaves it soaked, cold puts it out and leaves
nothing, heat thaws a frosty one and dries a soaked one.

The bursts and badges are signs (`SignMesh` in `net.wirenook.assets`):
flat artwork in the avatar's own mesh that its own material turns to face
whoever looks. They cost triangles and nothing else, and folded away they
are not even a speck. That also means they need the avatar's materials to
be the ones `net.wirenook.assets` generates; on any other avatar the
sounds play and nothing is drawn. The bursts stand to the right of the
head and the badges to the left, sized for a figure about 1.7 m tall.

### Tester

A chunky toy with a pistol grip, held in the right hand.

**Heads.** A dial picks one of nine heads for the muzzle (Contacts >
Tester > Head). Each is a contact sender with that trait's tags, live only
while its head is out, and each idles in its own way: the flame flickers,
the fan spins, the glove bounces on its spring. Hold the head against a
receiver to test it. Choosing a head plays its sound.

**Shots.** Choose one under Shot, and a fist (a trigger pull, on most
controllers; there is a Fire button in the menu for the rest) fires it, at
one piece of ammunition a shot:

| Shot | Flight | Carries |
| --- | --- | --- |
| Dart | Straight to where a ray from the muzzle lands, within 30 m, in an eighth of a second. It sticks there for five seconds, quivering, with a burst. With nothing in reach it flies out of sight. | `Projectile`, `Damage`, `DamageSharp` |
| Floater | Straight ahead at two metres a second for twelve metres. It pops against the first surface in its way. | `Projectile`, `Water`, `Wet` |
| Lob | Up along the aim and down to floor level seven metres out, in 1.4 s. It lands with a thud and lies there. | `Projectile`, `Damage`, `DamageBlunt` |

The dart is how to see what a world's surfaces are: where it sticks is
where the ray hit, on every viewer's own client. The floor the lob lands
on is the level the wearer stands on, not what is under the landing spot;
on a slope or a stair it lands in the air or below the ground.

**Ammunition.** The hopper holds six, shown as pips on its back. It takes
one from anything tagged `Ammunition` that enters it: the pouch on the
wearer's own right hip, someone else's, or a crate in a world. Dip the
tool into the pouch.

**How a shot flies.** Nothing is simulated. A shot is an object whose
position is a weighted mix of points that were frozen in the world at the
moment of firing (`FreezeToWorld` on a constraint): the muzzle and the
ray's end for a straight line; the muzzle, a point ahead of it and a point
on the floor for an arc. The animator moves the weight along. Three points
weighted (1-t)², 2t(1-t) and t² is a quadratic curve, which is exactly the
path of something thrown. One synced bit says "fire", and each viewer's
client freezes the points where it sees the hand at that moment and plays
the flight itself, so two viewers' shots differ by however far the hand
moved during the network delay.

A fist is a button while the tester is out, and the prefab says so with a
`WirenookHandClaim`; an avatar that reads those shows no expression for
it.

### Shield

Tagged `Shield`, for anything that cares. Fire or heat held against it
chars it a stage every 1.2 s, with flames along its edge while it is being
heated; take the heat away and it stays as charred as it got. A fourth
stage burns it to a scatter of ash, and four seconds later a fresh one
grows back. Water washes the char off at any stage. Anything tagged as
damage, a weapon or a projectile clonks off it.

This is a progress bar an avatar keeps without a number: each stage is an
animator state, heating is a state with a clock in it, and losing the heat
drops back to the stage reached. Every viewer's client works it out from
its own contacts, so someone who arrives halfway sees a clean shield until
it is next heated.

### Target range

"Targets" in the menu leaves the stand in the world two and a half metres
in front of you, facing you, where it stays for everyone including people
who arrive later (it is a synced anchor from `net.wirenook.world-sync`).
A bullseye with rabbit ears stands at one end and a carrot rides the rail
from side to side. Either tips over backwards when anything tagged
`Projectile`, `Damage`, `DamageBlunt`, `DamageSharp` or `Weapon` touches
it, with a ping, lies there two seconds and stands up again.

### Android and iOS

Every prefab is marked PC-only and is left out of mobile builds: the
reactions are drawn by a shader those platforms do not have, and the rest
is more contacts than they allow.

## Limits and unknowns

- **None of it has run in the VRChat client.** It builds, ranks (an
  avatar carrying all four is Medium on PC), and every layer and curve was
  read back from a built avatar pointing at objects that exist. The signs,
  the tools in their hands and the pouch were rendered in the editor.
  Nothing has seen a contact fire.
- **`CollisionTag` parameters.** The reactions, the shield and the targets
  all rest on VRChat writing `{parameter}_CollisionTag_{tag}` for a
  receiver whose advanced parameters are set to collision tags, as its
  documentation says. If the names or the timing differ, all three fail
  together.
- **A sender under a bone scaled to nothing.** The heads' senders are also
  switched off by object while their head is away; the shots' are not, and
  rely on a contact of no size touching nothing.
- **Freezing.** That an object frozen to the world on one frame reads the
  position it had on that frame, that a constraint mixing frozen points
  follows them, and that all of it survives the wearer walking away, are
  taken from how the laser pointer's ping already works in
  `net.wirenook.adventure-tools`, which is itself untried.
- **The ray** is cast against worlds and players, by every viewer, from
  the hand as they see it.
- **Timings and sizes** are first guesses: the charring, how long things
  linger, the reach of each shot, the receivers' radii.
- **One shot at a time.** Firing again recalls whatever is still out, once
  it has had six tenths of a second.
- **The floater's pop** is drawn at the end of the ray, where the floater
  is when it pops, not on the floater itself.

## Rebuilding the generated assets

Everything under `Generated/` and `Prefabs/` is written by
`Tools > Wirenook > Contacts > Rebuild`
(`Wirenook.Contacts.Editor.ContactsBuild.Rebuild`). The models come from
`blender/`; see `blender/README.md`.

## Development

Requires Unity 2022.3.22f1 (see `ProjectSettings/ProjectVersion.txt`) via a VPM
client (prefer [ALCOM](https://vrc-get.anatawa12.com/en/alcom/)), and the
[.NET SDK](https://dotnet.microsoft.com/download) 11 for the headless checks.

The Unity project at the repository root is the development harness. It
takes `net.wirenook.assets` and `net.wirenook.world-sync` from checkouts of
[wirenook-assets](https://github.com/CassidyPrather/wirenook-assets) and
[world-sync](https://github.com/CassidyPrather/world-sync) beside this one. The simplest way to get that layout is to
work in [cass-avatar](https://github.com/CassidyPrather/cass-avatar), which
mounts this repository and its siblings as submodules under `modules/`.

```bash
scripts/check-meta.sh          # every visible file has a committed .meta
scripts/check-manifests.py     # package.json sanity across Packages/
scripts/format.sh --check      # dotnet-format over the CI-visible C#
scripts/test.sh                # headless NUnit run of Runtime/Core + Tests
scripts/build-packages.sh      # VPM .zip + .unitypackage per package -> dist/
```

Pre-commit hook: `git config core.hooksPath .githooks`

Release: bump `version` in the package's `package.json`, commit and push,
then create a GitHub release tagged with that version. CI attaches the `.zip`
and `.unitypackage`; the listing at
[CassidyPrather/vpm](https://github.com/CassidyPrather/vpm) picks them up
once this repository is in its `githubRepos`.

## Legal

Copyright 2026 Cassidy Prather <cassidy@wirenook.net>

Everything in this repository henceforth is licensed under
[AGPLv3](https://www.gnu.org/licenses/agpl-3.0.html) (See `LICENSE`) unless
otherwise specified.

As a special exception, the copyright holders give permission to link this
Program with the VRChat SDK and with Unity Technologies' proprietary engine
components, and to convey the resulting work under terms of your choice,
provided that you also convey the Corresponding Source of this Program under
the terms of the GNU Affero General Public License version 3 in all other
respects. (This exception also in `LICENSE_ADDENDUM`.)

## Credits

Descended from https://github.com/vrchat-community/template-package
([VRCHAT DISTRO LICENSE FILE](https://github.com/vrchat-community/template-package/blob/d9cf13fe9f56867cbf7315a4dbbf1901bc1537ec/Packages/com.vrchat.core.bootstrap/License.md))

Third-party material is inventoried in [CREDITS.md](CREDITS.md).
