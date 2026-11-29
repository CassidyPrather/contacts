using System;
using System.Collections.Generic;

namespace Wirenook.SkillChecks
{
    /// <summary>One part of what a check needs: so many of these tags, counted one way or the other.</summary>
    public sealed class TagGroup
    {
        public readonly string[] Tags;
        public readonly int Need;

        /// <summary><see cref="SkillRules.CountTags"/> or <see cref="SkillRules.CountSources"/>.</summary>
        public readonly int Mode;

        public TagGroup(int need, int mode, params string[] tags)
        {
            if (tags == null || tags.Length == 0) throw new ArgumentException("a group needs at least one tag");
            if (need < 1) throw new ArgumentException("a group needs at least one of its tags");
            if (mode == SkillRules.CountTags && need > tags.Length)
                throw new ArgumentException($"a group of {tags.Length} tags cannot need {need} different ones");
            Tags = tags;
            Need = need;
            Mode = mode;
        }

        /// <summary>Any one of these tags.</summary>
        public static TagGroup AnyOf(params string[] tags)
        {
            return new TagGroup(1, SkillRules.CountTags, tags);
        }

        /// <summary>That many different tags out of these.</summary>
        public static TagGroup DifferentOf(int need, params string[] tags)
        {
            return new TagGroup(need, SkillRules.CountTags, tags);
        }

        /// <summary>That many different people (or loose objects), each bringing any of these tags.</summary>
        public static TagGroup SourcesOf(int need, params string[] tags)
        {
            return new TagGroup(need, SkillRules.CountSources, tags);
        }
    }

    /// <summary>Another check being in a range of progress, standing in a group like a tag.</summary>
    public sealed class SignalSpec
    {
        /// <summary>The name it goes by in groups. Starts with <see cref="SkillTags.SignalPrefix"/>.</summary>
        public readonly string Name;
        public readonly float Min;
        public readonly float Max;

        public SignalSpec(string name, float min, float max)
        {
            if (name == null || !name.StartsWith(SkillTags.SignalPrefix, StringComparison.Ordinal))
                throw new ArgumentException($"a signal's name starts with {SkillTags.SignalPrefix}");
            if (min > max) throw new ArgumentException("a signal's range runs from its lower end to its upper end");
            Name = name;
            Min = min;
            Max = max;
        }

        /// <summary>The other check is complete.</summary>
        public static SignalSpec WhenComplete(string name)
        {
            return new SignalSpec(name, 1f, 1f);
        }
    }

    /// <summary>
    /// A check, as a person describes it: what must touch it, what undoes it, what the master keys
    /// are, how fast it moves in each state and what happens at the ends. This is the description
    /// both sides are generated from: a world behaviour takes <see cref="Compile"/>'s arrays, an
    /// avatar animator takes the same groups, rates and thresholds and builds states and clips of
    /// the durations given by <see cref="SecondsToFill"/> and its neighbours.
    /// </summary>
    public sealed class CheckSpec
    {
        /// <summary>Every group must have what it needs. None at all: only drift and master keys move the check.</summary>
        public readonly List<TagGroup> Groups = new List<TagGroup>();

        /// <summary>Any of these present and the check regresses, whatever else is touching.</summary>
        public string[] CancelTags = new string[0];

        /// <summary>A contact entering with one of these completes the check outright.</summary>
        public string[] CompleteTags = new string[0];

        /// <summary>A contact entering with one of these resets the check outright. In both lists: a toggle.</summary>
        public string[] ResetTags = new string[0];

        /// <summary>
        /// Tags the check hears only from senders that are part of a world, never from an
        /// avatar's: a puzzle that wants the world's own torch, not a tester an avatar carries.
        /// The world builder gives such a check a second receiver that takes world contacts only.
        /// Tags not listed are heard from everything, as before.
        /// </summary>
        public string[] WorldOnlyTags = new string[0];

        /// <summary>Other checks whose progress counts as a tag while it is in a range.</summary>
        public readonly List<SignalSpec> Signals = new List<SignalSpec>();

        /// <summary>Progress per second while the groups are satisfied.</summary>
        public float AdvanceRate = 1f;

        /// <summary>Progress lost per second while a cancel tag is present.</summary>
        public float CancelRate = 1f;

        /// <summary>Drift per second while nothing drives the check and it is not full. Negative empties.</summary>
        public float IdleRate;

        /// <summary>Drift per second while nothing drives the check and it is full. Negative: it does not stay complete by itself.</summary>
        public float CompleteRate;

        /// <summary>How much proximity matters to the advancing rate: 0 not at all, 1 entirely.</summary>
        public float ProximityWeight;

        /// <summary>Levels proximity is rounded to. See <see cref="SkillClock.ProximityScale"/>.</summary>
        public int ProximitySteps = 5;

        /// <summary>Once full it stays full, whatever touches it, until reset.</summary>
        public bool Latch;

        /// <summary>A latched check resets itself this many seconds after latching. 0: never.</summary>
        public float ResetAfter;

        /// <summary>Where it starts, and where a reset puts it.</summary>
        public float StartProgress;

        public CheckSpec Need(TagGroup group)
        {
            Groups.Add(group);
            return this;
        }

        public CheckSpec Signal(SignalSpec signal)
        {
            Signals.Add(signal);
            return this;
        }

        /// <summary>Seconds of uninterrupted, full-proximity contact from empty to full.</summary>
        public float SecondsToFill => AdvanceRate == 0f ? float.PositiveInfinity : 1f / Math.Abs(AdvanceRate);

        /// <summary>Seconds a cancel tag takes from full to empty.</summary>
        public float SecondsToCancel => CancelRate == 0f ? float.PositiveInfinity : 1f / Math.Abs(CancelRate);

        /// <summary>Seconds a part-filled check left alone takes to empty (or, drifting up, to fill); infinite when it holds.</summary>
        public float SecondsToDrift => IdleRate == 0f ? float.PositiveInfinity : 1f / Math.Abs(IdleRate);

        /// <summary>Seconds a full, unlatched check left alone takes to empty; infinite when it holds.</summary>
        public float SecondsToFade => CompleteRate >= 0f ? float.PositiveInfinity : 1f / -CompleteRate;

        /// <summary>The flat form the rules work on. Throws when the check names more tags than a mask holds.</summary>
        public CompiledCheck Compile()
        {
            var table = new List<string>();

            int Bits(IEnumerable<string> tags)
            {
                int mask = 0;
                foreach (string tag in tags)
                {
                    if (string.IsNullOrEmpty(tag)) throw new ArgumentException("an empty tag");
                    int index = table.IndexOf(tag);
                    if (index < 0)
                    {
                        if (table.Count >= SkillRules.MaxTags)
                            throw new InvalidOperationException($"a check can name at most {SkillRules.MaxTags} tags");
                        index = table.Count;
                        table.Add(tag);
                    }
                    mask |= 1 << index;
                }
                return mask;
            }

            var compiled = new CompiledCheck
            {
                GroupMasks = new int[Groups.Count],
                GroupNeeds = new int[Groups.Count],
                GroupModes = new int[Groups.Count],
            };
            for (int g = 0; g < Groups.Count; g++)
            {
                compiled.GroupMasks[g] = Bits(Groups[g].Tags);
                compiled.GroupNeeds[g] = Groups[g].Need;
                compiled.GroupModes[g] = Groups[g].Mode;
            }

            compiled.CancelMask = Bits(CancelTags);
            compiled.CompleteMask = Bits(CompleteTags);
            compiled.ResetMask = Bits(ResetTags);

            compiled.SignalMasks = new int[Signals.Count];
            compiled.SignalMin = new float[Signals.Count];
            compiled.SignalMax = new float[Signals.Count];
            for (int s = 0; s < Signals.Count; s++)
            {
                compiled.SignalMasks[s] = Bits(new[] { Signals[s].Name });
                compiled.SignalMin[s] = Signals[s].Min;
                compiled.SignalMax[s] = Signals[s].Max;
            }

            compiled.Tags = table.ToArray();
            var contactTags = new List<string>();
            foreach (string tag in table)
            {
                if (!tag.StartsWith(SkillTags.SignalPrefix, StringComparison.Ordinal)) contactTags.Add(tag);
            }
            compiled.ContactTags = contactTags.ToArray();
            var worldOnly = new List<string>();
            foreach (string tag in WorldOnlyTags ?? new string[0])
            {
                if (string.IsNullOrEmpty(tag)) throw new ArgumentException("an empty tag");
                // A world-only tag the check never names has no receiver to go on.
                if (contactTags.Contains(tag) && !worldOnly.Contains(tag)) worldOnly.Add(tag);
            }
            compiled.WorldContactTags = worldOnly.ToArray();
            compiled.SharedContactTags = contactTags.FindAll(tag => !worldOnly.Contains(tag)).ToArray();

            foreach (TagGroup group in Groups)
            {
                foreach (string tag in group.Tags)
                {
                    if (!tag.StartsWith(SkillTags.SignalPrefix, StringComparison.Ordinal)) continue;
                    if (!Signals.Exists(signal => signal.Name == tag))
                        throw new InvalidOperationException($"a group needs the signal {tag}, which the check does not define");
                }
            }

            return compiled;
        }
    }

    /// <summary>A <see cref="CheckSpec"/> as flat arrays: what <see cref="SkillRules"/> takes and a world behaviour stores.</summary>
    public sealed class CompiledCheck
    {
        /// <summary>The tag table. Bit i of every mask stands for Tags[i]. Signals are in it too.</summary>
        public string[] Tags;

        /// <summary>The table without signals: every collision tag the check's receivers carry between them.</summary>
        public string[] ContactTags;

        /// <summary>Of <see cref="ContactTags"/>, those heard from anything: the receiver that takes every contact carries these.</summary>
        public string[] SharedContactTags;

        /// <summary>Of <see cref="ContactTags"/>, those heard only from a world's own senders (<see cref="CheckSpec.WorldOnlyTags"/>).</summary>
        public string[] WorldContactTags;

        public int[] GroupMasks;
        public int[] GroupNeeds;
        public int[] GroupModes;
        public int CancelMask;
        public int CompleteMask;
        public int ResetMask;
        public int[] SignalMasks;
        public float[] SignalMin;
        public float[] SignalMax;
    }

    /// <summary>What a selection of tags a player may carry looks like, as a person describes it.</summary>
    public sealed class LoadoutSpec
    {
        public sealed class Group
        {
            public readonly string Name;
            public readonly int Most;
            public readonly string[] Tags;

            public Group(string name, int most, params string[] tags)
            {
                Name = name;
                Most = most;
                Tags = tags;
            }
        }

        /// <summary>Every tag on offer, in the order of the buttons.</summary>
        public readonly List<string> Tags = new List<string>();

        public readonly List<Group> Groups = new List<Group>();

        /// <summary>At most this many tags in all. Below zero: no limit beyond the groups'.</summary>
        public int Most = -1;

        /// <summary>Adds a group and, to the offer, whichever of its tags are not on it yet.</summary>
        public LoadoutSpec Offer(string name, int most, params string[] tags)
        {
            foreach (string tag in tags)
            {
                if (!Tags.Contains(tag)) Tags.Add(tag);
            }
            Groups.Add(new Group(name, most, tags));
            return this;
        }

        public int[] GroupMasks()
        {
            if (Tags.Count > SkillRules.MaxTags)
                throw new InvalidOperationException($"a loadout can offer at most {SkillRules.MaxTags} tags");
            var masks = new int[Groups.Count];
            string[] table = Tags.ToArray();
            for (int g = 0; g < Groups.Count; g++) masks[g] = SkillRules.Mask(table, Groups[g].Tags);
            return masks;
        }

        public int[] GroupMost()
        {
            var most = new int[Groups.Count];
            for (int g = 0; g < Groups.Count; g++) most[g] = Groups[g].Most;
            return most;
        }

        /// <summary>The tags a selection stands for, in offer order.</summary>
        public string[] Selected(int selection)
        {
            var chosen = new List<string>();
            for (int i = 0; i < Tags.Count; i++)
            {
                if ((selection & (1 << i)) != 0) chosen.Add(Tags[i]);
            }
            return chosen.ToArray();
        }
    }
}
