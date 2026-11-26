using UdonSharp;
using UnityEngine;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// What a check sounds like: a loop while it advances, rising in pitch as it fills, another
    /// while it regresses, and single sounds on completing and on ceasing to be complete. A client
    /// that arrives to a check already complete hears nothing.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SkillSound : UdonSharpBehaviour
    {
        public SkillCheck check;

        /// <summary>Plays the loops. Its own clip and loop flag are overwritten.</summary>
        public AudioSource loop;
        public AudioClip advancingLoop;
        public AudioClip regressingLoop;
        public float pitchEmpty = 0.8f;
        public float pitchFull = 1.5f;

        /// <summary>Plays the single sounds.</summary>
        public AudioSource oneShot;
        public AudioClip completeClip;
        public AudioClip incompleteClip;

        private int _heard = -1;

        private void Update()
        {
            if (check == null) return;
            int state = check.state;

            if (loop != null && loop.isPlaying) loop.pitch = Mathf.Lerp(pitchEmpty, pitchFull, check.progress);
            if (state == _heard) return;

            bool first = _heard < 0;
            bool was = _heard == SkillClock.Complete;
            _heard = state;

            if (loop != null)
            {
                AudioClip wanted = state == SkillClock.Advancing ? advancingLoop : state == SkillClock.Regressing ? regressingLoop : null;
                if (wanted == null)
                {
                    loop.Stop();
                }
                else
                {
                    loop.clip = wanted;
                    loop.loop = true;
                    loop.pitch = Mathf.Lerp(pitchEmpty, pitchFull, check.progress);
                    loop.Play();
                }
            }

            if (first || oneShot == null) return;
            if (state == SkillClock.Complete && completeClip != null) oneShot.PlayOneShot(completeClip);
            else if (was && incompleteClip != null) oneShot.PlayOneShot(incompleteClip);
        }
    }
}
