using UdonSharp;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// A check in a world: it sits beside a VRC Contact Receiver, fills while the right tags touch
    /// it, empties while the wrong ones do, and drifts by itself in between. The rules are the
    /// engine-free ones in <see cref="SkillRules"/> and <see cref="SkillClock"/>; this is the part
    /// that listens to contacts and talks to the network.
    ///
    /// Networking. Contact events arrive on every client, so every client keeps its own list of
    /// what is touching. Only the owner acts on it. The owner never sends progress as it moves: it
    /// sends four values (progress at a moment, the rate per second, that moment in server time,
    /// whether it is latched) and only when the rate or the latch changes. Every client, the owner
    /// included, works progress and state out from those four, so a late joiner needs nothing but
    /// the last message, and a new owner carries on from it with the contacts it sees itself.
    ///
    /// Do not fill the arrays by hand: describe the check as a CheckSpec and let
    /// SkillCheckBuilder (editor) compile it into this component.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class SkillCheck : UdonSharpBehaviour
    {
        // What it needs. See CompiledCheck.
        public string[] tags;
        public int[] groupMasks;
        public int[] groupNeeds;
        public int[] groupModes;
        public int cancelMask;
        public int completeMask;
        public int resetMask;

        /// <summary>Other checks whose progress, while in a range, counts as the tag at signalMasks[i].</summary>
        public SkillCheck[] signalSources;
        public int[] signalMasks;
        public float[] signalMin;
        public float[] signalMax;

        // How fast it moves. See CheckSpec.
        public float advanceRate = 1f;
        public float cancelRate = 1f;
        public float idleRate;
        public float completeRate;
        public float proximityWeight;
        public int proximitySteps = 5;
        public bool latch;
        public float resetAfter;
        public float startProgress;

        /// <summary>
        /// The player whose own contact enters becomes the owner. For checks meant to be worked by
        /// one person at a time: they get no lag, and contacts only they can see (local-only ones)
        /// count. Leave off for checks several people work together.
        /// </summary>
        public bool followToucher;

        /// <summary>The receiver on this object. Needed only for proximity.</summary>
        public VRCContactReceiver receiver;

        /// <summary>
        /// Told when the state changes, on every client: "OnSkillChanged" always, "OnSkillComplete"
        /// on becoming complete, "OnSkillIncomplete" on ceasing to be. A client that joins a
        /// complete check is told it is complete, so handlers must not mind hearing it late.
        /// </summary>
        public UdonSharpBehaviour[] listeners;

        /// <summary>Progress as of this frame, 0 to 1. Read it; do not write it.</summary>
        [System.NonSerialized] public float progress;

        /// <summary>State as of this frame: one of the SkillClock constants. Read it; do not write it.</summary>
        [System.NonSerialized] public int state;

        [UdonSynced] private float _progress;
        [UdonSynced] private float _rate;
        [UdonSynced] private double _stamp;
        [UdonSynced] private bool _latched;

        private const int MostContacts = 24;
        private const float ProximityInterval = 0.2f;
        private const float PruneInterval = 1f;

        private ContactSenderProxy[] _senders;
        private int[] _masks;
        private int[] _sources;
        private int _count;
        private int[] _allMasks;
        private int[] _allSources;
        private bool[] _signalOn;
        private int _looseSource = -1;
        private float _scale = 1f;
        private float _nextProximity;
        private float _nextPrune;
        private int _told = -1;
        private bool _ready;

        private void Start()
        {
            Ready();
            if (Networking.IsOwner(gameObject))
            {
                _progress = SkillClock.Clamp01(startProgress);
                Evaluate(Networking.GetServerTimeInSeconds(), true);
            }
            Show();
        }

        private void Ready()
        {
            if (_ready) return;
            _ready = true;
            int signals = signalSources == null ? 0 : signalSources.Length;
            _senders = new ContactSenderProxy[MostContacts];
            _masks = new int[MostContacts];
            _sources = new int[MostContacts];
            _allMasks = new int[MostContacts + signals];
            _allSources = new int[MostContacts + signals];
            _signalOn = new bool[signals];
        }

        // ---- reading it ----

        /// <summary>Progress at this instant, 0 to 1.</summary>
        public float GetProgress()
        {
            if (_latched) return 1f;
            return SkillClock.Extrapolate(_progress, _rate, _stamp, Networking.GetServerTimeInSeconds());
        }

        public int GetState()
        {
            return SkillClock.State(GetProgress(), _rate, _latched);
        }

        public bool IsComplete()
        {
            return GetState() == SkillClock.Complete;
        }

        /// <summary>How many contacts this client sees inside.</summary>
        public int GetContactCount()
        {
            return _count;
        }

        // ---- asking it ----

        /// <summary>Completes the check outright, as a master key does. Anyone may ask; the owner does it.</summary>
        public void Complete()
        {
            if (Networking.IsOwner(gameObject)) OwnerComplete();
            else SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(OwnerComplete));
        }

        /// <summary>Puts the check back where it starts, unlatched. Anyone may ask; the owner does it.</summary>
        public void ResetCheck()
        {
            if (Networking.IsOwner(gameObject)) OwnerReset();
            else SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(OwnerReset));
        }

        public void OwnerComplete()
        {
            if (!Networking.IsOwner(gameObject)) return;
            Ready();
            Signals();
            double now = Networking.GetServerTimeInSeconds();
            if (latch) Send(now, 1f, 0f, true);
            else Send(now, 1f, RateFrom(1f, false), false);
        }

        public void OwnerReset()
        {
            if (!Networking.IsOwner(gameObject)) return;
            Ready();
            // Look at the other checks first: when a lever resets a door and what the door waits
            // for in one go, the door must not start from what they were a frame ago.
            Signals();
            float start = SkillClock.Clamp01(startProgress);
            Send(Networking.GetServerTimeInSeconds(), start, RateFrom(start, false), false);
        }

        // ---- contacts: every client keeps the list, the owner acts ----

        public override void OnContactEnter(ContactEnterInfo contactInfo)
        {
            Ready();
            int mask = SkillRules.Mask(tags, contactInfo.matchingTags);
            if (mask == 0 || _count >= MostContacts) return;

            VRCPlayerApi player = contactInfo.contactSender.player;
            bool human = Utilities.IsValid(player);
            _senders[_count] = contactInfo.contactSender;
            _masks[_count] = mask;
            if (human)
            {
                _sources[_count] = player.playerId;
            }
            else
            {
                // A sender nobody wears is a source of its own.
                _sources[_count] = _looseSource;
                _looseSource--;
            }
            _count++;

            if (followToucher && human && player.isLocal && !Networking.IsOwner(gameObject))
                Networking.SetOwner(Networking.LocalPlayer, gameObject);
            if (!Networking.IsOwner(gameObject)) return;

            int action = SkillRules.MasterAction(mask, completeMask, resetMask, GetState() == SkillClock.Complete);
            if (action == SkillRules.MasterComplete)
            {
                OwnerComplete();
            }
            else if (action == SkillRules.MasterReset)
            {
                OwnerReset();
            }
            else
            {
                Sample();
                Evaluate(Networking.GetServerTimeInSeconds(), false);
            }
        }

        public override void OnContactExit(ContactExitInfo contactInfo)
        {
            Ready();
            for (int i = 0; i < _count; i++)
            {
                if (_senders[i] != contactInfo.contactSender) continue;
                Forget(i);
                break;
            }

            if (!Networking.IsOwner(gameObject)) return;
            Sample();
            Evaluate(Networking.GetServerTimeInSeconds(), false);
        }

        private void Forget(int index)
        {
            _count--;
            _senders[index] = _senders[_count];
            _masks[index] = _masks[_count];
            _sources[index] = _sources[_count];
        }

        /// <summary>Drops contacts whose sender is gone without having left: a player who quit, an object switched off.</summary>
        private bool Prune()
        {
            bool dropped = false;
            for (int i = _count - 1; i >= 0; i--)
            {
                if (_senders[i].isValid) continue;
                Forget(i);
                dropped = true;
            }
            return dropped;
        }

        public override void OnOwnershipTransferred(VRCPlayerApi player)
        {
            // The new owner carries on from what was last sent, with what it sees touching.
            if (!Utilities.IsValid(player) || !player.isLocal) return;
            Ready();
            Sample();
            Evaluate(Networking.GetServerTimeInSeconds(), false);
        }

        // ---- time ----

        private void Update()
        {
            if (Networking.IsOwner(gameObject)) OwnerUpdate();
            Show();
        }

        private void OwnerUpdate()
        {
            double now = Networking.GetServerTimeInSeconds();
            bool look = false;

            if (Signals()) look = true;

            float time = Time.time;
            if (proximityWeight > 0f && _count > 0 && time >= _nextProximity)
            {
                _nextProximity = time + ProximityInterval;
                float before = _scale;
                Sample();
                if (_scale != before) look = true;
            }

            if (_count > 0 && time >= _nextPrune)
            {
                _nextPrune = time + PruneInterval;
                if (Prune()) look = true;
            }

            // The two things that happen with nobody touching anything: arriving at an end, and a
            // latched check's time running out.
            if (_rate != 0f && now - _stamp >= SkillClock.SecondsToEnd(_progress, _rate)) look = true;
            if (_latched && resetAfter > 0f && now - _stamp >= resetAfter) look = true;

            if (look) Evaluate(now, false);
        }

        /// <summary>Reads the other checks this one takes signals from. True if any moved into or out of its range.</summary>
        private bool Signals()
        {
            bool changed = false;
            for (int s = 0; s < _signalOn.Length; s++)
            {
                SkillCheck source = signalSources[s];
                bool on = source != null && SkillRules.InRange(source.GetProgress(), signalMin[s], signalMax[s]);
                if (on == _signalOn[s]) continue;
                _signalOn[s] = on;
                changed = true;
            }
            return changed;
        }

        /// <summary>The nearest contact that counts towards a group sets the pace of advancing.</summary>
        private void Sample()
        {
            _scale = 1f;
            if (proximityWeight <= 0f || receiver == null) return;

            int wanted = SkillRules.Wanted(groupMasks);
            float nearest = 0f;
            bool any = false;
            for (int i = 0; i < _count; i++)
            {
                if ((_masks[i] & wanted) == 0 || !_senders[i].isValid) continue;
                float near = receiver.CalculateProximity(_senders[i]);
                if (!any || near > nearest) nearest = near;
                any = true;
            }
            if (any) _scale = SkillClock.ProximityScale(nearest, proximityWeight, proximitySteps);
        }

        private float RateFrom(float from, bool latched)
        {
            int count = _count;
            for (int i = 0; i < _count; i++)
            {
                _allMasks[i] = _masks[i];
                _allSources[i] = _sources[i];
            }
            for (int s = 0; s < _signalOn.Length; s++)
            {
                if (!_signalOn[s]) continue;
                _allMasks[count] = signalMasks[s];
                _allSources[count] = -100000 - s;
                count++;
            }

            bool satisfied = SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, _allMasks, _allSources, count);
            bool cancelled = SkillRules.Cancelled(cancelMask, _allMasks, count);
            return SkillClock.NextRate(latched, SkillClock.Drive(satisfied, cancelled), from,
                advanceRate, cancelRate, idleRate, completeRate, _scale);
        }

        /// <summary>The owner looks at what is touching and at the clock, and sends if the answer changed.</summary>
        private void Evaluate(double now, bool force)
        {
            if (_latched && resetAfter > 0f && now - _stamp >= resetAfter)
            {
                OwnerReset();
                return;
            }

            float at = _latched ? 1f : SkillClock.Extrapolate(_progress, _rate, _stamp, now);
            bool latched = SkillClock.Latches(latch, _latched, at);
            if (latched) at = 1f;
            float rate = RateFrom(at, latched);
            if (force || rate != _rate || latched != _latched) Send(now, at, rate, latched);
        }

        private void Send(double now, float at, float rate, bool latched)
        {
            _progress = at;
            _rate = rate;
            _stamp = now;
            _latched = latched;
            RequestSerialization();
            Show();
        }

        /// <summary>Works out progress and state for this frame and tells the listeners if the state changed.</summary>
        private void Show()
        {
            progress = GetProgress();
            state = SkillClock.State(progress, _rate, _latched);
            if (state == _told) return;

            bool was = _told == SkillClock.Complete;
            _told = state;
            if (listeners == null) return;
            for (int i = 0; i < listeners.Length; i++)
            {
                UdonSharpBehaviour listener = listeners[i];
                if (listener == null) continue;
                listener.SendCustomEvent("OnSkillChanged");
                if (state == SkillClock.Complete) listener.SendCustomEvent("OnSkillComplete");
                else if (was) listener.SendCustomEvent("OnSkillIncomplete");
            }
        }
    }
}
