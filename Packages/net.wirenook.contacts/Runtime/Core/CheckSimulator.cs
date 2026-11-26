using System;
using System.Collections.Generic;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// The four values a check's owner sends, and all anybody needs to know what the check is doing
    /// at any later moment.
    /// </summary>
    public struct SkillSnapshot
    {
        public float Progress;
        public float Rate;
        public double Stamp;
        public bool Latched;

        public float ProgressAt(double now)
        {
            return Latched ? 1f : SkillClock.Extrapolate(Progress, Rate, Stamp, now);
        }

        public int StateAt(double now)
        {
            return SkillClock.State(ProgressAt(now), Rate, Latched);
        }
    }

    /// <summary>
    /// A check run in plain C#: the owner's side of the world behaviour, step for step, on the same
    /// rules. It is what the tests exercise, and the reference for anything else that has to behave
    /// like a check (an avatar's animator, say): feed it the same contacts and compare.
    ///
    /// Time is whatever the caller says it is, in seconds. Nothing here reads a clock.
    /// </summary>
    public sealed class CheckSimulator
    {
        private readonly CheckSpec _spec;
        private readonly CompiledCheck _compiled;

        private readonly List<int> _handles = new List<int>();
        private readonly List<int> _masks = new List<int>();
        private readonly List<int> _sources = new List<int>();
        private readonly List<float> _proximities = new List<float>();
        private readonly bool[] _signals;
        private int _nextHandle = 1;

        private SkillSnapshot _sent;

        /// <summary>How many times the owner has had to send. The design's promise is that this stays small.</summary>
        public int Sends { get; private set; }

        public CheckSimulator(CheckSpec spec, double now = 0d)
        {
            _spec = spec;
            _compiled = spec.Compile();
            _signals = new bool[_compiled.SignalMasks.Length];
            _sent = new SkillSnapshot { Progress = SkillClock.Clamp01(spec.StartProgress), Stamp = now };
            Evaluate(now, true);
        }

        public CompiledCheck Compiled => _compiled;

        /// <summary>What a client that is not the owner has to go on.</summary>
        public SkillSnapshot Snapshot => _sent;

        public float Progress(double now)
        {
            return _sent.ProgressAt(now);
        }

        public int State(double now)
        {
            return _sent.StateAt(now);
        }

        public bool IsComplete(double now)
        {
            return State(now) == SkillClock.Complete;
        }

        /// <summary>
        /// A contact enters. <paramref name="source"/> says who brought it: contacts of one source
        /// count once in a group that counts sources. Returns a handle to take it out again with.
        /// Tags the check does not know are ignored, as a receiver would never report them.
        /// </summary>
        public int Enter(double now, int source, params string[] tags)
        {
            return Enter(now, source, 1f, tags);
        }

        public int Enter(double now, int source, float proximity, params string[] tags)
        {
            int mask = SkillRules.Mask(_compiled.Tags, Contactable(tags));
            int handle = _nextHandle++;
            if (mask == 0) return handle; // nothing in common: the receiver would not have fired

            _handles.Add(handle);
            _masks.Add(mask);
            _sources.Add(source);
            _proximities.Add(proximity);

            bool complete = SkillClock.State(Progress(now), _sent.Rate, _sent.Latched) == SkillClock.Complete;
            int action = SkillRules.MasterAction(mask, _compiled.CompleteMask, _compiled.ResetMask, complete);
            if (action == SkillRules.MasterComplete) Complete(now);
            else if (action == SkillRules.MasterReset) Reset(now);
            else Evaluate(now, false);
            return handle;
        }

        public void Exit(double now, int handle)
        {
            int index = _handles.IndexOf(handle);
            if (index < 0) return;
            _handles.RemoveAt(index);
            _masks.RemoveAt(index);
            _sources.RemoveAt(index);
            _proximities.RemoveAt(index);
            Evaluate(now, false);
        }

        /// <summary>A contact moves within the check: its proximity, 0 at the edge to 1 at the centre.</summary>
        public void Move(double now, int handle, float proximity)
        {
            int index = _handles.IndexOf(handle);
            if (index < 0) return;
            _proximities[index] = proximity;
            Evaluate(now, false);
        }

        /// <summary>Another check moved into or out of the range a signal stands for.</summary>
        public void SetSignal(double now, string name, bool present)
        {
            for (int s = 0; s < _spec.Signals.Count; s++)
            {
                if (_spec.Signals[s].Name != name) continue;
                _signals[s] = present;
                Evaluate(now, false);
                return;
            }
            throw new ArgumentException("no signal named " + name);
        }

        /// <summary>
        /// The owner's regular look at the clock. Needed for the two things that happen with nobody
        /// touching anything: progress arriving at an end, and a latched check's time running out.
        /// </summary>
        public void Tick(double now)
        {
            // Only those two things make the owner act on the clock alone. A look at any other
            // moment changes nothing: a drift goes on at the rate it began with, so a full check
            // left alone fades at its complete rate all the way, not just until the next look.
            bool arrived = _sent.Rate != 0f && now - _sent.Stamp >= SkillClock.SecondsToEnd(_sent.Progress, _sent.Rate);
            bool timeIsUp = _sent.Latched && _spec.ResetAfter > 0f && now - _sent.Stamp >= _spec.ResetAfter;
            if (arrived || timeIsUp) Evaluate(now, false);
        }

        /// <summary>Completes the check outright, as a master key does.</summary>
        public void Complete(double now)
        {
            bool latched = _spec.Latch;
            Send(now, 1f, latched ? 0f : Rate(1f, false), latched);
        }

        /// <summary>Puts the check back where it starts, unlatched, as a master key does.</summary>
        public void Reset(double now)
        {
            float start = SkillClock.Clamp01(_spec.StartProgress);
            Send(now, start, Rate(start, false), false);
        }

        /// <summary>
        /// Another client becomes the owner: it starts from what was last sent and from the
        /// contacts it sees itself. Contacts are seen by every client, so normally these are the
        /// same ones; this simulator keeps its own, and the caller clears or re-enters them to
        /// model a client that sees something else.
        /// </summary>
        public void Adopt(double now, SkillSnapshot sent)
        {
            // Not forced: like any owner it sends only if what it sees changes the rate or the
            // latch. What was sent stays as it was otherwise, stamp included, and the stamp of a
            // latched check is what ResetAfter counts from.
            _sent = sent;
            Evaluate(now, false);
        }

        public void ClearContacts()
        {
            _handles.Clear();
            _masks.Clear();
            _sources.Clear();
            _proximities.Clear();
        }

        private string[] Contactable(string[] tags)
        {
            // A contact cannot bring a signal, whatever it calls its tags.
            var real = new List<string>();
            foreach (string tag in tags)
            {
                if (tag != null && !tag.StartsWith(SkillTags.SignalPrefix, StringComparison.Ordinal)) real.Add(tag);
            }
            return real.ToArray();
        }

        private float Rate(float progress, bool latched)
        {
            int count = _masks.Count;
            var masks = new int[count + _signals.Length];
            var sources = new int[count + _signals.Length];
            _masks.CopyTo(masks);
            _sources.CopyTo(sources);
            for (int s = 0; s < _signals.Length; s++)
            {
                if (!_signals[s]) continue;
                masks[count] = _compiled.SignalMasks[s];
                sources[count] = -1000 - s;
                count++;
            }

            bool satisfied = SkillRules.Satisfied(_compiled.GroupMasks, _compiled.GroupNeeds, _compiled.GroupModes, masks, sources, count);
            bool cancelled = SkillRules.Cancelled(_compiled.CancelMask, masks, count);

            // The nearest contact that counts towards a group sets the pace.
            int wanted = SkillRules.Wanted(_compiled.GroupMasks);
            float nearest = 0f;
            bool any = false;
            for (int i = 0; i < _masks.Count; i++)
            {
                if ((_masks[i] & wanted) == 0) continue;
                any = true;
                if (_proximities[i] > nearest) nearest = _proximities[i];
            }
            float scale = any ? SkillClock.ProximityScale(nearest, _spec.ProximityWeight, _spec.ProximitySteps) : 1f;

            return SkillClock.NextRate(latched, SkillClock.Drive(satisfied, cancelled), progress,
                _spec.AdvanceRate, _spec.CancelRate, _spec.IdleRate, _spec.CompleteRate, scale);
        }

        private void Evaluate(double now, bool force)
        {
            float progress = _sent.ProgressAt(now);
            bool latched = SkillClock.Latches(_spec.Latch, _sent.Latched, progress);

            if (_sent.Latched && _spec.ResetAfter > 0f && now - _sent.Stamp >= _spec.ResetAfter)
            {
                Reset(now);
                return;
            }

            if (latched) progress = 1f;
            float rate = Rate(progress, latched);
            if (force || rate != _sent.Rate || latched != _sent.Latched) Send(now, progress, rate, latched);
        }

        private void Send(double now, float progress, float rate, bool latched)
        {
            _sent = new SkillSnapshot { Progress = progress, Rate = rate, Stamp = now, Latched = latched };
            Sends++;
        }
    }
}
