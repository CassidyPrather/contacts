# Wirenook Contacts

VRChat contacts, put to use. One package, `net.wirenook.contacts`, with two
things in it:

- **A kit for avatars**, on VRChat's standard contact tags: something that
  reacts to each of them, a hand tool that emits each of them and launches
  things, a shield that burns, and targets to set down.
- **Skill checks**, for worlds and for avatars: something carrying the
  right tags touches a thing for long enough, and it happens. A campfire
  that fire lights and cold puts out. A gizmo a technician repairs while
  somebody else keeps it cool. Planks that burn.

The package serves both kinds of project, so it names neither VRChat SDK as
a dependency. Each part compiles only where what it needs is installed, and
whoever installs the package adds those:

| Part | Where | Needs |
| --- | --- | --- |
| The kit | `Editor/Kit/` | VRChat Avatars SDK 3.10.6 or newer, [Modular Avatar](https://modular-avatar.nadena.dev/), [`net.wirenook.assets`](https://github.com/CassidyPrather/wirenook-assets), [`net.wirenook.world-sync`](https://github.com/CassidyPrather/world-sync) |
| Skill checks on an avatar | `Editor/Avatar/` | The same four |
| Skill checks in a world | `Runtime/World/`, `Editor/World/` | VRChat Worlds SDK 3.7 or newer (UdonSharp comes with it) |
| The rules of a check | `Runtime/Core/` | Nothing: engine-free C#, tested with plain dotnet (291 tests) |

Skill checks were a package of their own (`net.wirenook.skill-checks`) for a
few days and were folded into this one before either was released; the
assemblies and namespaces still say `Wirenook.SkillChecks`.

## The tags

VRChat documents a set of
[built-in contact tags](https://creators.vrchat.com/common-components/contacts/built-in-contact-tags/).
The body-part ones (`Head`, `Hand`, `Finger` and so on) it puts on every
avatar itself. The "object trait" ones it does nothing with: they are a
standard, there so that one person's avatar or world can act on another's
without the two having met. This package uses all nineteen of those:

| Tag | Emitted by | Reacted to by |
| --- | --- | --- |
| `Fire`, `Hot` | Tester, fire head | Reactions (flares orange, toasty), shield (burns) |
| `Cold`, `Freezer` | Tester, ice head | Reactions (BRR, frosty) |
| `Water`, `Wet` | Tester, water head; the floater | Reactions (SPLASH, soaked), shield (washes clean) |
| `Wind` | Tester, wind head | Reactions (WHOOSH) |
| `Damage`, `DamageBlunt` | Tester, glove head; the lob | Reactions (a bright flash), shield (clonk), targets |
| `Damage`, `DamageSharp` | Tester, pointy head; the dart | Reactions (a red flash), shield, targets |
| `Weapon` | Tester, glove and pointy heads | Reactions (OUCH), shield, targets |
| `Projectile` | The dart, the floater, the lob | Reactions (blinks red), shield, targets |
| `Shield` | The shield | |
| `Ammunition` | The pouch | The tester's hopper |
| `Consumable`, `ConsumableFood` | Tester, snack head | Reactions (YUM) |
| `ConsumableDrink` | Tester, water head | Reactions (YUM) |
| `Brush` | Tester, brush head | Reactions (SOFT) |
| `Dye` | Tester, paint roller head | Reactions (SPLAT) |

Tags are case-sensitive; `ContactsBuild.Tags` has them as VRChat spells
them. Everything here is a toy: scuffs, bursts and noises, nothing worse.

## The kit

Drag a prefab onto an avatar; Modular Avatar adds its menu entry,
parameters and animator at build time. `Wirenook Contacts` puts all four
behind one "Contacts" menu entry, which makes one avatar that two people
can clone to try both halves of every test.

| Prefab | What it does | Synced bits | Rank cost |
| --- | --- | --- | --- |
| `Wirenook Contact Reactions` | What happens to you when something with one of the traits touches you, with a sound: heat flares you orange, cold turns you towards ice, water darkens you, a blow flashes you, dye splashes you. Heat, cold, water and dye stick, as a colour you keep, until another undoes them. Wind, food and a brush put up a word. | 0 | 2 contacts, 1 audio source, about 1,300 triangles |
| `Wirenook Contact Tester` | A hand tool with nine heads, each emitting one trait by touch, that also fires a dart, a floater and a lob from a hopper of six. With a pouch of ammunition for your hip. | 26 | 16 contacts, 1 raycast, 6 constraints, 4 meshes with a material slot each, 1 audio source |
| `Wirenook Burning Shield` | A wooden shield on the back of your left hand that chars under fire, burns to ash and grows back, washes clean under water and clonks when struck. | 1 | 2 contacts, 1 audio source |
| `Wirenook Target Range` | A stand to leave in the world, with a bullseye and a target that rides a rail. Each tips over when hit. | 67 | 2 contacts (and 6 local ones), 4 meshes with a material slot each, 7 constraints, 1 audio source |

The audio sources are marked as shareable, so an avatar built with
`net.wirenook.assets` carries one for the reactions, the tester and the
shield together; the range keeps its own, because it stands in the world.

**Put away is off.** While the tester, the shield or the targets are put
away, every contact on them is switched off, not just shrunk: a contact
scaled to nothing is a point, and a point inside someone's receiver still
touches it. The tester's shots, likewise, carry their tags only while they
fly. The reactions have no switch; they are always on.

### Reactions

Two receivers do all of it, a capsule round the body and a ball at the
head. Each lists its tags and asks VRChat for a bool per tag
(`advancedParameters`: `WN/Touch_CollisionTag_Fire` and so on), so one
receiver tells fire from water. They are not local-only: every viewer's
client evaluates them itself, which is why nothing is synced. Two people
can disagree for a moment about a touch that only just reached.

| Touching | What it does to the avatar | Sound | Sticks as |
| --- | --- | --- | --- |
| `Fire`, `Hot` | Flares orange, twice, in a second | sizzle | Toasty (warm in colour and flickering, with a flame badge, 12 s) after 1.5 s of it |
| `Freezer`, `Cold` | Turns towards ice and comes back | frost | Frosty (pale blue, with a snowflake, 12 s) after 1.5 s |
| `Water`, `Wet` | Goes dark, as wet things do | splash | Soaked (dark, with a drop, 8 s) at once |
| `Wind` | The word WHOOSH beside the head | whoosh | |
| `DamageBlunt` | A bright flash, gone in a third of a second | bonk | |
| `DamageSharp` | A red flash | boing | |
| `Projectile`, `Damage`, `Weapon` | Blinks red twice | bonk | |
| `Dye` | A splash of magenta | splash | Dyed (magenta from head to foot, 8 s) at once |
| `ConsumableFood`, `ConsumableDrink`, `Consumable` (head) | The word YUM | collect | |
| `Brush` (head) | The word SOFT | chime | |

What sticks, one thing at a time, and each undoes another: water puts a
toasty avatar out and leaves it soaked, cold puts it out and leaves
nothing, heat thaws a frosty one and dries a soaked one, and water
washes dye off.

**The colour is the avatar's own.** A reaction multiplies the main colour
of every material on the avatar (`_Color`, on every renderer alike), so
it needs no shape key and nothing of any particular model: it is the same
on cass, on the robot and on anything else drawn by the shared toon
material. Two amounts per channel are kept as animator parameters, one
for the moment and one for what has stuck, and one layer writes their sum
less 1, so a flash shows over a lasting tint. Wind, food and a brush would
move a body or please it, which an avatar of unknown shape cannot be made
to show; those three keep a word on a burst.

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

**Shots.** A fist fires (grip and trigger, on most controllers; a thumb
lifted off its rest makes no difference, and there is a Fire button in the
menu for the rest), at one piece of ammunition a shot. It fires darts
unless another shot is chosen under Shot:

| Shot | Flight | Carries |
| --- | --- | --- |
| Dart | Straight to where a ray from the muzzle lands, within 30 m, at up to 18 m a second. It sticks there for two and a half seconds, quivering, with a burst. With nothing in reach it flies the whole 30 m and is gone. | `Projectile`, `Damage`, `DamageSharp` |
| Floater | Straight ahead at two metres a second for twelve metres. It pops against the first surface in its way. | `Projectile`, `Water`, `Wet` |
| Lob | Up along the aim and down to floor level seven metres out, in 1.4 s. It lands with a thud and lies there. | `Projectile`, `Damage`, `DamageBlunt` |

The dart is how to see what a world's surfaces are: where it sticks is
where the ray hit, on every viewer's own client. The floor the lob lands
on is the level the wearer stands on, not what is under the landing spot;
on a slope or a stair it lands in the air or below the ground.

A dart used to arrive in an eighth of a second whatever the distance,
which no contact receiver between the muzzle and the wall ever saw: a
receiver looks once a frame, and the dart was past in less. The targets
of this package stand in the open, with nothing for the ray to land on,
so a dart aimed straight at one went through it unnoticed. At 18 m a
second a dart moves 0.4 m between looks at 45 frames a second, and its
sender and a target's receiver are wider than that together. How far it
has to go is only known as it is fired, and a clip has one length, so the
range is cut into ten stretches with a clip each; within a stretch a
nearer surface is reached in the same time, a little more slowly.

**Told without words.** The wearer alone sees a small mark where the shot
will land (the end of the ray, or the spot on the floor where a lob comes
down) for as long as there is something to fire. With the hopper empty
the mark is gone, a pull only clicks, and the pouch at the hip swells and
shrinks, for everyone to see, until the tool has been dipped in it.

**Ammunition.** The hopper holds six, shown as pips on its back, and
starts full. It takes one from anything tagged `Ammunition` that enters
it: the pouch on the wearer's own right hip, someone else's, or a crate in
a world. Dip the tool into the pouch.

**In the hand.** The handle goes through the fist, from the thumb's side
down to the little finger's, with the barrel along the knuckles' line of
sight. A hand grip of `net.wirenook.assets` stands a prop with its top to
the back of the hand, which suits a torch or a wand and not a handle, so
the tool is turned a quarter about its barrel inside the grip.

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

## Skill checks

A check uses VRChat's own tag spellings (`Fire`, `Hot`, `Cold`, `Freezer`,
`Wet`, `Water`, `Wind`, `Damage`, ..., and the body-part tags every avatar
carries, `Hand`, `Torso`, `Head`), so any avatar's contacts work on a check
with no set-up, and so does the kit above: its tester lights the campfire.
Where VRChat has no word, skill checks add their own in the same style:
`Technician`, `GameMaster`. `SkillTags` lists them.

One set of rules serves worlds and avatars:

- `Runtime/Core/` is engine-free C#: what a check needs, how fast it moves,
  what state it is in.
- `Runtime/World/` is UdonSharp, for worlds.
- `Editor/Avatar/` builds the same `CheckSpec` into an avatar's animator.
  See "On an avatar" below.

There are two demonstrations. The world in
[wirenook-world](https://github.com/CassidyPrather/wirenook-world) builds
its contact lab, its grill and its puzzle dungeon from this. And
`Prefabs/Wirenook Campfire.prefab` is a drop-in avatar feature made of four
checks: a campfire to set down in the world, a match to light it with and
a marshmallow to toast over it.

### A check

A check has progress from 0 to 1, a **requirement**, and rates.

```csharp
var spec = new CheckSpec { AdvanceRate = 1f / 6f, CancelRate = 0.5f, IdleRate = -0.04f, Latch = true }
    .Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot));
spec.CancelTags = new[] { SkillTags.Cold, SkillTags.Freezer };
spec.CompleteTags = spec.ResetTags = new[] { SkillTags.GameMaster };

SkillCheck thaw = SkillCheckBuilder.Check(iceBlock, spec);   // editor code, world project
```

**The requirement** is a list of groups, all of which must be met:

| Group | Met when |
| --- | --- |
| `TagGroup.AnyOf(a, b, ...)` | any one of the tags is touching |
| `TagGroup.DifferentOf(n, a, b, c, ...)` | `n` different tags of the list are touching |
| `TagGroup.SourcesOf(n, a, b, ...)` | `n` different sources each bring any tag of the list |

A source is a player (all of one player's contacts count once) or, for a
sender nobody wears, that sender. "Three people standing in the ring" is
`SourcesOf(3, Torso)`. A check with no groups is moved only by its drift
and by master keys.

**Cancel tags** regress the check while any of them touches, whatever else
does. Cancelling beats advancing.

**Master tags**: a contact *entering* with a `CompleteTags` tag completes
the check outright; with a `ResetTags` tag it resets it. A tag in both lists
is a toggle: it completes a check that is not complete and resets one that
is. Master tags do not count towards groups.

**World-only tags** (`WorldOnlyTags`, in a world only) are heard from the
world's own senders and never from an avatar's: a puzzle that wants the
world's torch is not solved by a tester an avatar carries. The builder gives
such a check a second contact receiver, on the same object, that takes world
contacts only (`DynamicsUsageFlags.World`); every other tag stays on the
first, which hears everything. Left empty, a check has one receiver, as
before.

**Signals** let one check feed another: a name starting with `@` in a
group stands for another check's progress being in a range
(`SignalSpec.WhenComplete("@lit")`, `new SignalSpec("@band", 0.55f, 0.8f)`).
No contact can bring a signal. A door that opens when three puzzles are
done is a check with three signals and no contact tags of its own; "cook it
to between 55% and 80% and hold it there for four seconds" is a second check
that advances only while the first is in that band.

**Rates**, all per second:

| Field | When it applies |
| --- | --- |
| `AdvanceRate` | the requirement is met and nothing cancels |
| `CancelRate` | a cancel tag is touching |
| `IdleRate` | neither, and the check is not full. Signed: negative empties, positive fills by itself |
| `CompleteRate` | neither, and the check is full. Negative: it does not stay complete on its own |
| `ProximityWeight`, `ProximitySteps` | how much the nearest wanted contact's proximity scales `AdvanceRate`: 0 not at all, 1 entirely (a contact at the receiver's edge then advances nothing). Proximity is rounded up to `ProximitySteps` levels |

A big receiver with weight 0 is "somebody with the tag just has to be
nearby". A small receiver with weight 1 is "keep it in the right place for
the whole of it".

**At the ends**: with `Latch`, a check that becomes full stays full whatever
touches it, until reset (a master key, `ResetCheck()`, or by itself
`ResetAfter` seconds later). Without it, the check is complete only while
it is held full, and `CompleteRate` says what happens when it is let go.
`StartProgress` is where it starts and where a reset puts it.

**States**, derived, never stored: `SkillClock.Idle` (0), `Advancing` (1),
`Regressing` (2), `Complete` (3). Full and not falling is complete; empty
and not rising is idle.

### In a world

Everything is set up from editor code; there is no custom inspector.

| Behaviour | What it does |
| --- | --- |
| `SkillCheck` | The check. Sits beside a `VRC Contact Receiver` whose collision tags `SkillCheckBuilder.Check` sets. Public: `progress`, `state` (this frame's values, for reading), `GetProgress()`, `GetState()`, `IsComplete()`, `Complete()`, `ResetCheck()`, `listeners` |
| `SkillMotion` | Moves, turns or sizes a transform between a "from" and a "to" with progress: a bar, a dial, a door |
| `SkillGlow` | Colours renderers (through a property block) and optionally a light from progress or state |
| `SkillToggle` | Switches objects on and off by state, and by progress being below, inside or above a range |
| `SkillSound` | A loop while advancing, another while regressing, pitch rising with progress; single sounds on completing and on ceasing to be complete |
| `SkillAnimator` | Writes progress (float) and state (int) to Animator parameters |
| `SkillRelay` | Sends custom events of your choosing to other behaviours on completing and on ceasing to be complete; can reset other checks |
| `SkillButton` | An interactable that resets, or completes, a list of checks |
| `SkillLoadoutBadge`, `SkillLoadoutKiosk`, `SkillLoadoutButton` | Tags a player chooses to carry; see below |

Outputs hold a reference to a check and read it every frame. They sync
nothing. A `SkillToggle` must not sit on an object it switches off: it
could not switch it on again.

`listeners` on a check are told `OnSkillChanged` on every state change,
`OnSkillComplete` and `OnSkillIncomplete`. All of these run on every
client, including one that joins when the check is already complete.

Editor helpers (`Editor/World/`): `SkillCheckBuilder.Check(gameObject,
spec, signalSources...)`, `SkillCheckBuilder.Loadout(badge, loadoutSpec)`,
`SkillCheckBuilder.EnsurePrograms(report)` (program assets and UdonSharp
assembly definitions, made from code), and `UdonPrograms` (compile and
wait, add a behaviour with its UdonBehaviour, copy fields into it).

#### Networking

The design goal is that it cannot go wrong, not that it recovers.

- **One owner decides.** Contact events arrive on every client, so every
  client keeps its own list of what is touching, and only the object's
  owner acts on it. Nothing is counted twice.
- **The owner sends four values, and only when they change**: progress at a
  moment, the rate per second, that moment in server time, and whether the
  check is latched. Not progress as it moves. Filling a check from empty
  under one steady contact costs two messages after the one it starts
  with: one when the contact enters, one on arrival.
- **Everyone works the rest out.** Progress now is
  `progress + rate * (now - moment)`, clamped; state is a function of
  that, the rate and the latch (`SkillClock.Extrapolate`, `SkillClock.State`).
  The owner uses the same functions on the same four values as everybody
  else, so there is no second opinion to disagree with. A client predicts
  "complete" by itself at the moment the owner will.
- **A late joiner** gets the last four values from VRChat's manual sync and
  is at once where everyone is. Outputs are functions of progress and
  state, so doors are open and lamps lit for them with nothing replayed.
- **The owner leaves**: VRChat hands the object on; the new owner carries on
  from the last four values with the contacts it sees itself, and sends
  only if that changes the rate. A latched check keeps the moment it
  latched at, so `ResetAfter` is not restarted.
- **Clocks disagree**: a client whose server time reads earlier than the
  moment sent shows the progress sent and waits. Progress never runs
  backwards because of a clock. One whose clock is ahead is ahead by the
  rate times the difference, and no more.
- **Proximity** would make the rate change continuously, so it is sampled
  five times a second and rounded to steps; the owner sends when the step
  changes.
- `followToucher` (off by default) makes the player whose own contact
  enters the owner: for checks worked by one person at a time, who then
  feels no lag and whose local-only contacts count.

Limits: a check holds at most 24 contacts and names at most 30 tags; a
receiver carries at most 16 collision tags. A contact that only its
wearer's client can see (a local-only sender) does not count unless that
client owns the check.

#### A course of shapes

`ShapeCourse.Build` (`Editor/ShapeCourse/`, namespace
`Wirenook.ShapeCollector.World.Editor`) builds a collect-the-shapes course
into a scene: shapes to be taken in order by touching them, only the next
one on show, and a gate that opens after the last. It has no behaviour of
its own: each shape is a latched check that needs a body contact and the
shape before it complete, so the course is synced and right for late
joiners the way every check is. It is the world's counterpart of the shape
collector an avatar lays out from its menu (`net.wirenook.party-tricks`),
and the wirenook.net world's course is built by it.

#### Loadouts

For players whose avatar has no contacts of the right kind. A kiosk offers
tags under limits:

```csharp
var offer = new LoadoutSpec { Most = 2 }
    .Offer("Element", 1, SkillTags.Fire, SkillTags.Cold, SkillTags.Water, SkillTags.Wind)
    .Offer("Trade", 1, SkillTags.Technician);
```

"Up to N of M" is `Most`; "one from this group, two from that" is each
group's own most. `LoadoutRules` decides; choosing into a full group of one
replaces what was there.

What a player chose lives in a `SkillLoadoutBadge` under a `VRC Player
Object`: VRChat makes one per player, owned by that player, and syncs it to
late joiners. The badge is one synced integer and a contact sender that
follows its owner's hand and carries the chosen tags, for everyone. The
kiosk holds nothing; it passes presses to the presser's own badge and shows
them their selection.

An avatar that carries matching senders needs none of this. A check cannot
tell a badge from an avatar's contact from a torch somebody is holding.

### On an avatar

An animator cannot run Core's code, but it can obey the same description.
`AvatarSkillCheck` (`Editor/Avatar/`) builds a `CheckSpec` into one:

```csharp
var fire = new AvatarCheck("fire", new CheckSpec
{
    AdvanceRate = 1f / 2.5f,          // two and a half seconds of fire lights it
    CancelRate = 1f / 1.2f,
    IdleRate = -1f / 6f,              // half lit and left alone, it dies back
    CancelTags = new[] { SkillTags.Water, SkillTags.Wet },
}.Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot)))
{
    Sync = true,                                        // one synced bit: is it alight
    EmptyWhile = stowed => stowed.IfFalse("WN/Campfire"), // put away, it is out
    Look = clip => { /* one second of curves: what 0 to 1 looks like */ },
};

AvatarSkillCheck.Receiver(holder, fire, radius: 0.26f); // where it is touched
AvatarSkillCheck.Layers(fx, fire);                      // a ControllerBuilder from net.wirenook.assets
FeaturePrefab.Parameters(root, AvatarSkillCheck.Parameters(fire).ToArray());
```

What it makes:

- **A receiver** that says which of the check's tags touch it: VRChat
  keeps a value for each tag beside the receiver's own
  (`{parameter}_CollisionTag_{tag}`). Every viewer's client evaluates it
  for itself.
- **A Senses layer**: one blend tree that adds up, for each group, how
  many of its tags are present, and likewise the cancelling tags and the
  master keys. A signal is another check's progress read through a small
  blend tree, and counts like a tag.
- **A Drive layer** that decides from those sums what the contacts ask
  for, as `SkillClock.Drive` does, and holds the rate that goes with it in
  a parameter.
- **A layer named after the check** that plays the one-second `Look` at
  that rate, forwards, backwards or not at all, and rests at either end.
  The check's progress is a parameter (`fire.Progress`) that other layers
  may read: the campfire's sounds and smoke are ordinary layers that do.
- **A Keys layer** when the check has master keys: a key acts once, as it
  enters.

**Syncing.** Each client works a check out from the contacts it sees,
which agrees while people stand together and costs nothing. `Sync` spends
one bit on whether the check is full as the wearer sees it: the wearer's
copy decides that, and everyone else's follows it there and back. It is
for whoever arrives later or stood too far away to be shown the contacts.

**What an avatar cannot do that a world can:**

- Count who brought a tag. A group that counts sources is refused unless
  it needs one.
- Start anywhere but empty.
- Notice a second master key while a first is still touching.
- Round proximity to steps. It has no need to: nothing is sent.
- Re-choose its drift when a contact that settles nothing comes or goes:
  a full check left to fade goes on at its complete rate until something
  satisfies or cancels it.
- Be exact to the frame. A sum, a decision and a rate each take a frame
  to pass on, so an avatar's check runs three or four frames behind a
  world's, and a check that waits on another two or three more.

`AvatarCheck.Hears` lets a second stage of the same thing listen through
the first one's receiver.

#### The campfire

`SkillChecksBuild` generates `Prefabs/Wirenook Campfire.prefab`, which
adds a Campfire folder to the menu:

- **Campfire** sets a fire down in front of the wearer, where it stays
  for everyone (`net.wirenook.world-sync`). It catches from anything
  tagged `Fire` or `Hot` held among its logs for two and a half seconds,
  dies back if it is left half lit, and is put out by `Water` or `Wet`.
  Alight, its heart is `Fire` and `Hot` itself.
- **Match** puts a lit match in the right hand: `Fire` and `Hot`.
- **Marshmallow** puts a toasting stick in the left hand. The marshmallow
  toasts in five seconds at the heart of a fire and four times as slowly
  at its edge. From then on the same heat burns it: a second check that
  waits on the first. Burnt, it is alight, and `Fire` and `Hot` itself:
  held among the logs it lights the fire as the match does. A head eats
  it, anybody's, and there is a fresh one on the stick. It is tagged
  `ConsumableFood`.

The two flames that are carried, the match's and the marshmallow's, stand
straight up whichever way the hand is turned. Each is a part of a held
model and was modelled standing on it, so it used to lean with the hand:
a match in a fist burnt sideways. Its bone now takes its rotation, through
a constraint, from an object that stands with the avatar, which turns and
never tips.

It is heard as well as seen. A flame held to the logs brings a quiet
crackle before the fire is seen to have caught, a rush as it catches and
the full crackle after, which is a recording of a wood fire; water is a
hiss and going out a puff. Like every shared sound, these are cut from
CC0 recordings (see net.wirenook.assets). The marshmallow
ticks as it first colours, chimes when it is golden, hisses when it has
gone too far and rushes as it catches fire: each sound falls where the
marshmallow changes to the eye.

Nothing in it knows the other two are there. Another avatar's lighter
lights this fire, a world's bucket puts it out, and the fire toasts
whatever else listens for heat.

It costs 72 synced bits (66 of them the fire's place in the world), one
mesh and one material slot for the fire, which is a one-piece prop
(`OnePieceProp` in `net.wirenook.assets`), and three contact receivers. PC
only.

### Commands for skill checks

```bash
scripts/test.sh                # Runtime/Core + Tests with plain dotnet: 291 tests, a few seconds
scripts/check-meta.sh && scripts/check-manifests.py && scripts/format.sh --check
```

The UdonSharp side is compiled and play-tested from the world project
(`wirenook-world`: `scripts/world.sh all`), which references this package
in place.

The avatar side is compiled, generated and tried from an avatar project
that references the package the same way (`cass-avatar`). In its editor,
under `Tools > Wirenook > Skill Checks`: **Rebuild** regenerates the
campfire, and **Try the avatar side** runs `AvatarCheckTrial`. The props
are built by `blender/campfire/build_props.py`;
`blender/campfire/README.md` has their contract.

### What was verified of skill checks, and how

- **Core**: 291 dotnet tests (`Tests/Editor/`): requirements in all three
  counting modes, rates and their signs, every state corner, proximity
  steps, latching and `ResetAfter`, master keys and the toggle, signals,
  the number of messages an owner sends, replicas agreeing with the owner
  at sampled times, clock skew both ways, ownership transfer, late joiners,
  loadout limits.
- **World behaviours**: compiled by UdonSharp in the world project (the
  engine-free assembly included: its static methods are called across the
  assembly boundary), and played in ClientSim by that project's tests with
  the world's own contact senders: a check filling under fire and the four
  sent values reproducing its progress; cancel beating advance; latching;
  a master key completing and resetting; two checks feeding a third; three
  sources needed; two tags from two sources; proximity slowing the rate
  (0.2 at the centre, 0.12 further out); a tippable target resetting itself;
  the kiosk's limits and the badge's tags on ClientSim's player object.

- **The avatar side**: `AvatarCheckTrial` plays the same contacts through
  an animator built by `AvatarSkillCheck` and through `CheckSimulator`,
  on frames of uneven length, and compares their progress: advance, drift
  and cancel; two tags of three; a latch, both master keys and a latch
  timing out; a key that toggles; proximity; one check waiting on another;
  the campfire's own marshmallow rules. They stay within 0.035 of each
  other, allowing the animator the frames it runs behind. It also checks
  that a viewer's copy of a synced check waits for the wearer's bit and
  follows it. Unity's own animator does the avatar's part, in the editor.
- **The campfire**: built onto an avatar (`wirenook-bot` in `cass-avatar`,
  through Modular Avatar and Avatar Optimizer) and played there by a
  script that sets what the receivers would: the fire catching, burning,
  doused and smoking, and the marshmallow through all five of its looks,
  eaten and fresh again, each looked at in a picture.

### What was not verified of skill checks

- Nothing has run in the VRChat client. Avatars' contacts, real network
  latency, ownership transfer between real players, and a real late joiner
  are tested only as simulations in Core.
- ClientSim has one Udon world for all its players, so nothing here has run
  with an owner and a non-owner at once.
- `SkillAnimator`, `SkillRelay` and `followToucher` compile and are not
  exercised by any test.
- On an avatar, everything VRChat does itself: that a receiver writes its
  per-tag values into parameters an animator declares as floats, which the
  whole design rests on; that it still writes them for a receiver that
  reports proximity; the wearer's parameter driver and the synced bit;
  sounds; and the campfire staying where it is put.
- In an avatar project the world side's program assets (`.asset` files
  beside the scripts in `Runtime/World`) import as assets whose script is
  missing. That has been harmless.

## Limits and unknowns of the kit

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

Everything under `Generated/` and `Prefabs/` is written by code, in an
avatar project: the kit by `Tools > Wirenook > Contacts > Rebuild`
(`Wirenook.Contacts.Editor.ContactsBuild.Rebuild`), the campfire by
`Tools > Wirenook > Skill Checks > Rebuild`
(`Wirenook.SkillChecks.Avatar.Editor.SkillChecksBuild.Rebuild`). The models
come from `blender/` (the kit's props; see `blender/README.md`) and
`blender/campfire/` (the campfire, match and skewer; see its README).

## Development

Requires Unity 2022.3.22f1 (see `ProjectSettings/ProjectVersion.txt`) via a VPM
client (prefer [ALCOM](https://vrc-get.anatawa12.com/en/alcom/)), and the
[.NET SDK](https://dotnet.microsoft.com/download) 11 for the headless checks.

The Unity project at the repository root is the development harness, an
avatar project. It
takes `net.wirenook.assets` and `net.wirenook.world-sync` from checkouts of
[wirenook-assets](https://github.com/CassidyPrather/wirenook-assets) and
[world-sync](https://github.com/CassidyPrather/world-sync) beside this one. The simplest way to get that layout is to
work in [cass-avatar](https://github.com/CassidyPrather/cass-avatar), which
mounts this repository and its siblings as submodules under `modules/`.
The world side is compiled and played from
[wirenook-world](https://github.com/CassidyPrather/wirenook-world), which
does the same.

```bash
scripts/check-meta.sh          # every visible file has a committed .meta
scripts/check-manifests.py     # package.json sanity across Packages/
scripts/format.sh --check      # dotnet-format over the CI-visible C#
scripts/test.sh                # headless NUnit run of Runtime/Core + Tests
scripts/build-packages.sh      # VPM .zip + .unitypackage per package -> dist/
```

Pre-commit hook and git filters: `scripts/setup-git.sh`

Release: bump `version` in the package's `package.json`, commit and push,
then push a tag named for that version (`v` and the number). CI makes the GitHub release and attaches the `.zip`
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
