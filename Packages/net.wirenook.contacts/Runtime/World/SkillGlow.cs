using UdonSharp;
using UnityEngine;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// Colours renderers, and optionally drives a light, from a check: a colour that runs from
    /// "empty" to "full" with progress, replaced by a state's own colour while the check is in a
    /// state that has one switched on. Colours go through a property block, so the material is
    /// shared and not copied.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SkillGlow : UdonSharpBehaviour
    {
        public SkillCheck check;
        public Renderer[] renderers;

        public Color emptyColor = Color.black;
        public Color fullColor = Color.white;

        public bool showAdvancing;
        public Color advancingColor = Color.white;
        public bool showRegressing;
        public Color regressingColor = Color.white;
        public bool showComplete;
        public Color completeColor = Color.white;

        /// <summary>Also written to the material's emission, times this. 0: the base colour only.</summary>
        public float emission;

        public Light lamp;
        public float lampEmpty;
        public float lampFull = 1f;

        private MaterialPropertyBlock _block;
        private float _shownProgress = -1f;
        private int _shownState = -1;

        private void Update()
        {
            if (check == null) return;
            float progress = check.progress;
            int state = check.state;
            if (progress == _shownProgress && state == _shownState) return;
            _shownProgress = progress;
            _shownState = state;

            Color color = Color.Lerp(emptyColor, fullColor, progress);
            if (state == SkillClock.Complete && showComplete) color = completeColor;
            else if (state == SkillClock.Advancing && showAdvancing) color = advancingColor;
            else if (state == SkillClock.Regressing && showRegressing) color = regressingColor;

            if (_block == null) _block = new MaterialPropertyBlock();
            if (renderers != null)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer shown = renderers[i];
                    if (shown == null) continue;
                    shown.GetPropertyBlock(_block);
                    _block.SetColor("_Color", color);
                    if (emission > 0f) _block.SetColor("_EmissionColor", color * emission);
                    shown.SetPropertyBlock(_block);
                }
            }

            if (lamp != null)
            {
                lamp.color = color;
                lamp.intensity = Mathf.Lerp(lampEmpty, lampFull, progress);
            }
        }
    }
}
