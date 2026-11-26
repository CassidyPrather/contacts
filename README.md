# Wirenook Skill Checks

Contact- and time-based checks for VRChat: something carrying the right
tags touches a thing for long enough, and it happens. A campfire that
fire lights and cold puts out. A gizmo a technician repairs while somebody
else keeps it cool. Planks that burn.

Package: `net.wirenook.skill-checks`. One set of rules for worlds and for
avatars:

- `Runtime/Core/` is engine-free C#: what a check needs, how fast it moves,
  what state it is in. Plain dotnet tests it (291 tests).
- `Runtime/World/` is UdonSharp, for worlds. It compiles only where the
  VRChat Worlds SDK 3.7 or newer is installed, so the package can sit in an
  avatar project without errors.
- `Editor/Avatar/` is the avatar side: it builds the same `CheckSpec` into
  an avatar's animator. It compiles only where the Avatars SDK, Modular
  Avatar, `net.wirenook.assets` and `net.wirenook.world-sync` are all
  installed. See "On an avatar" below.

It uses VRChat's own tag spellings (`Fire`, `Hot`, `Cold`, `Freezer`,
`Wet`, `Water`, `Wind`, `Damage`, ..., and the body-part tags every avatar
carries, `Hand`, `Torso`, `Head`), so any avatar's contacts work on a check
with no set-up. Where VRChat has no word it adds its own in the same style:
`Technician`, `GameMaster`. `SkillTags` lists them.

There are two demonstrations. The world in
[wirenook-world](https://github.com/CassidyPrather/wirenook-world) builds
its contact lab, its grill and its puzzle dungeon from this. And
`Prefabs/Wirenook Campfire.prefab` is a drop-in avatar feature made of four
checks: a campfire to set down in the world, a match to light it with and
a marshmallow to toast over it.

## A check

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

## In a world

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

### Networking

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

### Loadouts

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

## On an avatar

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

### The campfire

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
  at its edge, and chimes when it is golden. From then on the same heat
  burns it: a second check that waits on the first. A head eats it,
  anybody's, and there is a fresh one on the stick. It is tagged
  `ConsumableFood`.

Nothing in it knows the other two are there. Another avatar's lighter
lights this fire, a world's bucket puts it out, and the fire toasts
whatever else listens for heat.

It costs 72 synced bits (66 of them the fire's place in the world), one
mesh and one material slot for the fire, which is a one-piece prop
(`OnePieceProp` in `net.wirenook.assets`), and three contact receivers. PC
only.

## Commands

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
are built by `blender/build_props.py`; `blender/README.md` has their
contract.

## What was verified, and how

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

## What was not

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

## Legal

Code is AGPL-3.0-or-later ([LICENSE](LICENSE)) with an exception that
permits linking with the VRChat SDK and Unity
([LICENSE_ADDENDUM](LICENSE_ADDENDUM)).

## Credits

[CREDITS.md](CREDITS.md).
