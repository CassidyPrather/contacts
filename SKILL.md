---
name: skill-checks
description: Contact- and time-based checks for VRChat worlds and avatars — an engine-free rule core (requirements of tag groups, rates, states, loadout limits), UdonSharp behaviours on top of it, and room for an avatar generator on the same rules
---

# skill-checks

Unity 2022.3 project at the repository root (a dev harness nobody has
needed to open: the world project is where this is compiled and played)
with the package `Packages/net.wirenook.skill-checks`. Code is
AGPL-3.0-or-later with the VRChat/Unity linking exception in
`LICENSE_ADDENDUM`.

## Repo Map

- `Packages/net.wirenook.skill-checks/Runtime/Core/` — engine-free C#, assembly `Wirenook.SkillChecks.Core` (`noEngineReferences`).
  - `SkillRules`, `SkillClock`, `LoadoutRules` — the rules, as static functions of numbers and arrays. **Udon calls these.**
  - `SkillTags` — the tag spellings.
  - `CheckSpec`, `TagGroup`, `SignalSpec`, `CompiledCheck`, `LoadoutSpec` — how a person describes a check; `Compile()` turns it into the arrays the rules take.
  - `CheckSimulator`, `SkillSnapshot` — the owner's side of a check in plain C#: what the tests drive, and the reference for any other implementation.
- `Packages/net.wirenook.skill-checks/Runtime/World/` — UdonSharp behaviours, assembly `Wirenook.SkillChecks.World`, with each behaviour's program asset beside it and the two UdonSharp assembly definitions (`*.asset`).
- `Packages/net.wirenook.skill-checks/Editor/World/` — `SkillCheckBuilder` (a `CheckSpec` onto a GameObject) and `UdonPrograms` (UdonSharp without a person in the editor).
- `Packages/net.wirenook.skill-checks/Editor/Avatar/` — not there yet: the avatar generator's place.
- `Packages/net.wirenook.skill-checks/Tests/Editor/` — the Core tests; plain dotnet and Unity both run them.
- The rest (`scripts/`, `.github/`, `Packages/.gitignore`, the vendored bootstrapper) is the house layout; see README.

## Commands

```bash
scripts/test.sh                                   # the Core tests, plain dotnet
scripts/check-meta.sh && scripts/check-manifests.py && scripts/format.sh --check
# The Udon side, from modules/wirenook-world (which references this package in place):
#   scripts/world.sh compile|rebuild|test
```

## Rules that are easy to break

- **`SkillRules`, `SkillClock` and `LoadoutRules` are compiled by UdonSharp into the behaviours that call them.** Keep them to static methods over primitives and arrays: no LINQ, no generics, no lambdas, no `ref`/`out`, no named arguments, no static fields other than `const`. Everything richer goes in the other Core files, which Udon never reaches.
- **Changing a signature in those three breaks the world behaviours**, and nothing in this repository's own tests will say so. Compile the world project after touching them.
- **Both assemblies are registered with UdonSharp** (`Runtime/World/Wirenook.SkillChecks.Core.asset` and `...World.asset`). Without the Core one UdonSharp cannot compile the calls into it.
- **`Runtime/World` and `Editor/World` compile only with the Worlds SDK** (`versionDefines` on `com.vrchat.worlds` defines `WIRENOOK_VRC_WORLDS`, which their `defineConstraints` require). Gate `Editor/Avatar` the same way on `com.vrchat.avatars`. Core must never reference either.
- **State is derived, never stored or sent.** What is synced is progress at a moment, the rate, the moment, and the latch. Anything that needs to know the state calls `SkillClock.State` on those.
- **The owner sends only when the rate or the latch changes.** A change that makes it send more often (a keep-alive, sending progress) throws away what the design is for; `CheckSimulator.Sends` and the tests in `CheckNetworkingTests` hold it to that.
- **`CheckSimulator` and `SkillCheck` are the same logic twice.** A change to how the owner decides goes into both, in the same order of steps.
- **A fade from full follows `CompleteRate` only while nothing makes the owner look.** A contact entering or leaving mid-fade re-chooses the drift, and below full that is `IdleRate`. Give the two the same value when a check must fade evenly.
- **Outputs run on every client and sync nothing.** A handler of `OnSkillComplete` will also run for someone who joins a completed check.
- **A `SkillToggle` must not sit on an object it switches off.**
- **Names starting with `@` are signals**, not contact tags: they are left out of the receiver's collision tags, and no contact can bring one.
- `Runtime/Core/` and `Tests/` compile with plain dotnet in CI: no `UnityEngine` there, classic NUnit asserts only.

## House Rules

- Every asset gets a `CREDITS.md` line at intake — source, author, license, URL.
- Nothing proprietary and nothing licence-incompatible enters this repository.
- Unity editor stays on 2022.3.22f1, the version VRChat supports.
- Version lives in `package.json`.
- The linking exception in `LICENSE_ADDENDUM` is load-bearing legal text. Don't reword it casually.
- Never weaken the `Packages/.gitignore` allowlist.
