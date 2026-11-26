using UdonSharp;
using UnityEngine;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// Passes a check's completing, and its ceasing to be complete, on to other behaviours as
    /// custom events of your choosing, and can complete or reset other checks in turn. It runs on
    /// every client, so the events it sends should be things each client does for itself (show,
    /// hide, play). Completing and resetting other checks is left to their owner.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SkillRelay : UdonSharpBehaviour
    {
        public SkillCheck check;

        public UdonSharpBehaviour[] targets;
        public string onComplete = "";
        public string onIncomplete = "";

        /// <summary>Reset when the watched check completes. Only the owner of each acts.</summary>
        public SkillCheck[] resetOnComplete;

        /// <summary>Tell a client that joins a check already complete. On by default: a door should be open for them too.</summary>
        public bool tellLateJoiners = true;

        private int _seen = -1;

        private void Update()
        {
            if (check == null) return;
            int state = check.state;
            if (state == _seen) return;

            bool first = _seen < 0;
            bool was = _seen == SkillClock.Complete;
            _seen = state;
            if (first && !tellLateJoiners) return;

            if (state == SkillClock.Complete)
            {
                Tell(onComplete);
                if (!first && resetOnComplete != null)
                {
                    for (int i = 0; i < resetOnComplete.Length; i++)
                    {
                        SkillCheck other = resetOnComplete[i];
                        if (other != null && VRC.SDKBase.Networking.IsOwner(other.gameObject)) other.OwnerReset();
                    }
                }
            }
            else if (was)
            {
                Tell(onIncomplete);
            }
        }

        private void Tell(string eventName)
        {
            if (eventName == null || eventName == "" || targets == null) return;
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != null) targets[i].SendCustomEvent(eventName);
            }
        }
    }
}
