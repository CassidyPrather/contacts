using UdonSharp;
using UnityEngine;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// Switches objects on and off with a check: by state (complete or not, advancing, regressing)
    /// and by progress being inside a range. The range is how a check with stages is shown: raw
    /// below it, done inside it, burnt above it.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SkillToggle : UdonSharpBehaviour
    {
        public SkillCheck check;

        public GameObject[] whenComplete;
        public GameObject[] whenIncomplete;
        public GameObject[] whenAdvancing;
        public GameObject[] whenRegressing;

        public float rangeMin;
        public float rangeMax = 1f;
        public GameObject[] insideRange;
        public GameObject[] belowRange;
        public GameObject[] aboveRange;

        private int _shownState = -1;
        private int _shownBand = -2;

        private void Update()
        {
            if (check == null) return;

            int state = check.state;
            if (state != _shownState)
            {
                _shownState = state;
                Set(whenComplete, state == SkillClock.Complete);
                Set(whenIncomplete, state != SkillClock.Complete);
                Set(whenAdvancing, state == SkillClock.Advancing);
                Set(whenRegressing, state == SkillClock.Regressing);
            }

            float progress = check.progress;
            int band = progress < rangeMin ? -1 : progress > rangeMax ? 1 : 0;
            if (band != _shownBand)
            {
                _shownBand = band;
                Set(belowRange, band < 0);
                Set(insideRange, band == 0);
                Set(aboveRange, band > 0);
            }
        }

        private void Set(GameObject[] objects, bool active)
        {
            if (objects == null) return;
            for (int i = 0; i < objects.Length; i++)
            {
                if (objects[i] != null) objects[i].SetActive(active);
            }
        }
    }
}
