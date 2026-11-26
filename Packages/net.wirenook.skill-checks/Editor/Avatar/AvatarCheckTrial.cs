using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Wirenook.Assets.Editor;

namespace Wirenook.SkillChecks.Avatar.Editor
{
    /// <summary>
    /// Plays the same contacts through an avatar's animator and through
    /// <see cref="CheckSimulator"/>, which is the rules as a world runs
    /// them, and says how far apart the two ever get.
    ///
    /// Unity's own animator does the avatar's side, in the editor and
    /// without play mode, on frames of uneven length. VRChat's parts are
    /// stood in for: the trial writes the values a contact receiver would,
    /// and, for the synced bit, plays the wearer's parameter driver by
    /// hand.
    ///
    /// An animator hears of a contact a few frames late (a sum, a decision
    /// and a rate each take a frame to pass on), so its progress is
    /// compared with the simulator's anywhere in the last tenth of a
    /// second. A check that waits on another hears of that one two or
    /// three frames later still, so it is given a twentieth of a second
    /// more for each check it reads; and since it hears of a contact
    /// leaving as soon as any other does, it ends a little behind for
    /// good, which it is allowed as well.
    /// </summary>
    public static class AvatarCheckTrial
    {
        private const double Window = 0.12;
        private const double WindowForEachSignal = 0.05;
        private const float Allowed = 0.03f;
        private const float AllowedForEachSignal = 0.02f;

        private sealed class Step
        {
            public double At;
            public string Tag;
            public bool On;
            public float Proximity = 1f;
        }

        private sealed class Trial
        {
            public string Name;
            public AvatarCheck[] Checks;
            public Step[] Steps;
            public double Until;
        }

        private static Step On(double at, string tag, float proximity = 1f) => new Step { At = at, Tag = tag, On = true, Proximity = proximity };
        private static Step Off(double at, string tag) => new Step { At = at, Tag = tag };

        private static IEnumerable<Trial> Trials()
        {
            yield return new Trial
            {
                Name = "advance, drift, cancel",
                Checks = new[]
                {
                    new AvatarCheck("fire", new CheckSpec
                    {
                        AdvanceRate = 0.5f, CancelRate = 0.8f, IdleRate = -0.1f, CancelTags = new[] { SkillTags.Water },
                    }.Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot))),
                },
                Steps = new[]
                {
                    On(0.5, SkillTags.Fire), Off(1.5, SkillTags.Fire), On(2.5, SkillTags.Hot), Off(5.0, SkillTags.Hot),
                    On(5.5, SkillTags.Water), Off(6.1, SkillTags.Water), On(7.0, SkillTags.Fire), On(7.6, SkillTags.Water),
                    Off(8.0, SkillTags.Water), Off(8.4, SkillTags.Fire),
                },
                Until = 14.0,
            };

            yield return new Trial
            {
                Name = "two of three, fading once left",
                Checks = new[]
                {
                    new AvatarCheck("hands", new CheckSpec { AdvanceRate = 0.4f, CompleteRate = -0.25f }
                        .Need(TagGroup.DifferentOf(2, SkillTags.HandL, SkillTags.HandR, SkillTags.Head))),
                },
                Steps = new[]
                {
                    On(0.3, SkillTags.HandL), On(1.0, SkillTags.HandR), Off(2.0, SkillTags.HandL), On(2.5, SkillTags.Head),
                    Off(5.0, SkillTags.HandR), Off(5.0, SkillTags.Head), On(7.0, SkillTags.HandL), On(7.0, SkillTags.Head),
                    Off(7.5, SkillTags.Head), Off(7.5, SkillTags.HandL),
                },
                Until = 10.0,
            };

            yield return new Trial
            {
                Name = "latch, master keys, time running out",
                Checks = new[]
                {
                    new AvatarCheck("lock", new CheckSpec
                    {
                        AdvanceRate = 0.5f, Latch = true, ResetAfter = 2f,
                        CompleteTags = new[] { SkillTags.GameMaster }, ResetTags = new[] { SkillTags.Technician },
                    }.Need(TagGroup.AnyOf(SkillTags.Weapon))),
                },
                Steps = new[]
                {
                    On(0.2, SkillTags.Weapon), Off(2.6, SkillTags.Weapon), On(5.0, SkillTags.GameMaster), Off(5.3, SkillTags.GameMaster),
                    On(6.0, SkillTags.Technician), Off(6.3, SkillTags.Technician), On(6.6, SkillTags.Weapon), Off(7.2, SkillTags.Weapon),
                    On(7.5, SkillTags.GameMaster), Off(7.8, SkillTags.GameMaster),
                },
                Until = 10.5,
            };

            yield return new Trial
            {
                Name = "a key that toggles",
                Checks = new[]
                {
                    new AvatarCheck("switch", new CheckSpec
                    {
                        AdvanceRate = 0.25f, CompleteTags = new[] { SkillTags.Brush }, ResetTags = new[] { SkillTags.Brush },
                    }.Need(TagGroup.AnyOf(SkillTags.Hot))),
                },
                Steps = new[]
                {
                    On(0.5, SkillTags.Brush), Off(1.0, SkillTags.Brush), On(2.0, SkillTags.Brush), Off(2.4, SkillTags.Brush),
                    On(3.0, SkillTags.Hot), Off(5.0, SkillTags.Hot), On(5.5, SkillTags.Brush), Off(5.8, SkillTags.Brush),
                },
                Until = 7.0,
            };

            yield return new Trial
            {
                Name = "nearer is faster",
                Checks = new[]
                {
                    new AvatarCheck("toast", new CheckSpec { AdvanceRate = 0.5f, ProximityWeight = 0.8f, ProximitySteps = 0 }
                        .Need(TagGroup.AnyOf(SkillTags.Fire))),
                },
                Steps = new[]
                {
                    On(0.2, SkillTags.Fire, 0.25f), On(2.0, SkillTags.Fire, 1f), On(2.8, SkillTags.Fire, 0f), Off(4.0, SkillTags.Fire),
                },
                Until = 5.0,
            };

            var toast = new AvatarCheck("toasted", new CheckSpec { AdvanceRate = 0.5f }.Need(TagGroup.AnyOf(SkillTags.Fire)));
            var burn = new AvatarCheck("burnt", new CheckSpec { AdvanceRate = 0.4f, Latch = true }
                .Signal(SignalSpec.WhenComplete("@toasted"))
                .Need(TagGroup.AnyOf(SkillTags.Fire))
                .Need(TagGroup.AnyOf("@toasted")));
            burn.Signals["@toasted"] = toast;
            yield return new Trial
            {
                Name = "one check waiting on another",
                Checks = new[] { toast, burn },
                Steps = new[] { On(0.2, SkillTags.Fire), Off(1.2, SkillTags.Fire), On(2.0, SkillTags.Fire), Off(4.0, SkillTags.Fire), On(4.5, SkillTags.Fire) },
                Until = 7.0,
            };

            // The demo's marshmallow: toasted, then burning, then eaten, which undoes both at once.
            var eaten = new AvatarCheck("eaten", new CheckSpec { AdvanceRate = 1f / 0.35f, IdleRate = -1f / 0.3f, CompleteRate = -1f / 0.8f }
                .Need(TagGroup.AnyOf(SkillTags.Head)));
            var golden = new AvatarCheck("golden", new CheckSpec { AdvanceRate = 0.5f, CancelRate = 5f, CancelTags = new[] { "@eaten" } }
                .Signal(SignalSpec.WhenComplete("@eaten"))
                .Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot)));
            golden.Signals["@eaten"] = eaten;
            var charred = new AvatarCheck("charred", new CheckSpec { AdvanceRate = 0.4f, CancelRate = 5f, CancelTags = new[] { "@eaten" } }
                .Signal(SignalSpec.WhenComplete("@eaten"))
                .Signal(SignalSpec.WhenComplete("@golden"))
                .Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot))
                .Need(TagGroup.AnyOf("@golden"))) { Hears = golden };
            charred.Signals["@eaten"] = eaten;
            charred.Signals["@golden"] = golden;
            yield return new Trial
            {
                Name = "toasted, burning, eaten",
                Checks = new[] { eaten, golden, charred },
                Steps = new[]
                {
                    On(0.2, SkillTags.Fire), Off(3.6, SkillTags.Fire), On(4.5, SkillTags.Head), Off(5.5, SkillTags.Head),
                    On(7.0, SkillTags.Hot), Off(8.0, SkillTags.Hot), On(8.2, SkillTags.Head), Off(8.4, SkillTags.Head),
                },
                Until = 10.0,
            };
        }

        /// <returns>One line for each trial, and for the synced bit; "FAILED" in a line that did not hold.</returns>
        public static string Run()
        {
            var report = new StringBuilder();
            foreach (var trial in Trials()) report.AppendLine(Compare(trial));
            report.AppendLine(Followers(latch: true));
            report.Append(Followers(latch: false));
            Debug.Log("[skill-checks] " + report);
            return report.ToString();
        }

        [MenuItem("Tools/Wirenook/Skill Checks/Try the avatar side")]
        private static void RunFromMenu() => Run();

        private static string Compare(Trial trial)
        {
            var fx = ControllerBuilder.InMemory("trial");
            foreach (var check in trial.Checks) AvatarSkillCheck.Layers(fx, check);
            var known = new HashSet<string>(fx.Controller.parameters.Select(parameter => parameter.name));
            var simulators = trial.Checks.Select(check => new CheckSimulator(check.Spec)).ToArray();
            var handles = trial.Checks.Select(_ => new Dictionary<string, int>()).ToArray();
            var touching = new Dictionary<string, float>();
            var history = trial.Checks.Select(_ => new Queue<(double time, float progress)>()).ToArray();
            var worst = new float[trial.Checks.Length];
            var worstAt = new double[trial.Checks.Length];

            var holder = new GameObject("Skill Check Trial") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var animator = holder.AddComponent<Animator>();
                animator.runtimeAnimatorController = fx.Controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                animator.Update(0f);

                // Frames as a headset, a desktop and a struggling phone would give them, mixed.
                var frames = new[] { 1f / 90f, 1f / 60f, 1f / 45f, 1f / 72f, 1f / 30f, 1f / 60f };
                var now = 0d;
                var next = 0;
                for (var frame = 0; now < trial.Until; frame++)
                {
                    for (; next < trial.Steps.Length && trial.Steps[next].At <= now; next++)
                    {
                        var step = trial.Steps[next];
                        if (step.On) touching[step.Tag] = step.Proximity;
                        else touching.Remove(step.Tag);
                        for (var index = 0; index < trial.Checks.Length; index++)
                        {
                            if (step.On && handles[index].TryGetValue(step.Tag, out var moved)) simulators[index].Move(now, moved, step.Proximity);
                            else if (step.On) handles[index][step.Tag] = simulators[index].Enter(now, next, step.Proximity, step.Tag);
                            else if (handles[index].TryGetValue(step.Tag, out var gone))
                            {
                                simulators[index].Exit(now, gone);
                                handles[index].Remove(step.Tag);
                            }

                            // What a receiver in proximity mode reports: the nearest of the tags it listens for.
                            var check = trial.Checks[index];
                            var heard = touching.Where(pair => known.Contains(check.Touching(pair.Key))).ToList();
                            animator.SetFloat(check.Contact, heard.Count == 0 ? 0f : heard.Max(pair => pair.Value));
                            if (known.Contains(check.Touching(step.Tag))) animator.SetFloat(check.Touching(step.Tag), step.On ? 1f : 0f);
                        }
                    }

                    for (var index = 0; index < trial.Checks.Length; index++)
                    {
                        // A world wires a signal to the other check's progress; so does this.
                        foreach (var signal in trial.Checks[index].Spec.Signals)
                        {
                            var other = Array.IndexOf(trial.Checks, trial.Checks[index].Signals[signal.Name]);
                            simulators[index].SetSignal(now, signal.Name, SkillRules.InRange(simulators[other].Progress(now), signal.Min, signal.Max));
                        }

                        simulators[index].Tick(now);
                    }

                    var seconds = frames[frame % frames.Length];
                    animator.Update(seconds);
                    now += seconds;

                    for (var index = 0; index < trial.Checks.Length; index++)
                    {
                        history[index].Enqueue((now, simulators[index].Progress(now)));
                        while (history[index].Peek().time < now - Window - WindowForEachSignal * trial.Checks[index].Spec.Signals.Count) history[index].Dequeue();
                        var shown = animator.GetFloat(trial.Checks[index].Progress);
                        // Anywhere the simulator's progress has been in that time: it
                        // moves without jumping, and at a brisk rate two looks at it
                        // a frame apart are further from each other than the allowance.
                        var least = history[index].Min(sample => sample.progress);
                        var most = history[index].Max(sample => sample.progress);
                        var apart = Mathf.Max(0f, least - shown, shown - most);
                        if (apart <= worst[index]) continue;
                        worst[index] = apart;
                        worstAt[index] = now;
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }

            var lines = trial.Checks.Select((check, index) =>
                check.Name + " at most " + worst[index].ToString("0.000", CultureInfo.InvariantCulture) + " apart (at " +
                worstAt[index].ToString("0.00", CultureInfo.InvariantCulture) + " s), " + simulators[index].Sends + " sends in a world");
            var holds = trial.Checks.Select((check, index) => worst[index] <= Allowed + AllowedForEachSignal * check.Spec.Signals.Count).All(held => held);
            return (holds ? "ok      " : "FAILED  ") + trial.Name + ": " + string.Join("; ", lines);
        }

        /// <summary>
        /// Someone else's copy of a synced check, with nothing touching it
        /// that they can see: it has to go where the wearer's bit says.
        /// </summary>
        private static string Followers(bool latch)
        {
            var check = new AvatarCheck("door", new CheckSpec { AdvanceRate = 0.5f, Latch = latch, CancelRate = 1f, CancelTags = new[] { SkillTags.Water } }
                .Need(TagGroup.AnyOf(SkillTags.Weapon))) { Sync = true };
            var fx = ControllerBuilder.InMemory("trial");
            AvatarSkillCheck.Layers(fx, check);
            var holder = new GameObject("Skill Check Trial") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var animator = holder.AddComponent<Animator>();
                animator.runtimeAnimatorController = fx.Controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                animator.Update(0f);
                animator.SetBool("IsLocal", false);

                float After(float seconds)
                {
                    for (var time = 0f; time < seconds; time += 1f / 60f) animator.Update(1f / 60f);
                    return animator.GetFloat(check.Progress);
                }

                // They see the contact too, but may not decide that it is full.
                animator.SetFloat(check.Touching(SkillTags.Weapon), 1f);
                var waiting = After(3f);
                var layer = Enumerable.Range(0, animator.layerCount).First(index => animator.GetLayerName(index) == "Check door");
                var held = animator.GetCurrentAnimatorStateInfo(layer).IsName("Moving");
                animator.SetBool(check.Done, true);
                var told = After(0.2f);
                var full = animator.GetCurrentAnimatorStateInfo(layer).IsName("Full");
                animator.SetFloat(check.Touching(SkillTags.Weapon), 0f);
                animator.SetBool(check.Done, false);
                var untold = After(0.3f);

                // Someone who arrives later sees nothing touch it at all.
                animator.SetBool(check.Done, true);
                var late = After(0.2f);

                var holds = waiting > 0.99f && held && told > 0.999f && full && untold < 0.001f && late > 0.999f;
                return (holds ? "ok      " : "FAILED  ") + "following the wearer's bit" + (latch ? " (latched)" : "") + ": " +
                       "waits at " + waiting.ToString("0.000", CultureInfo.InvariantCulture) + (held ? " without calling it full" : " AND CALLS IT FULL") +
                       ", told " + told.ToString("0.000", CultureInfo.InvariantCulture) +
                       ", untold " + untold.ToString("0.000", CultureInfo.InvariantCulture) +
                       ", arriving late " + late.ToString("0.000", CultureInfo.InvariantCulture);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }
    }
}
