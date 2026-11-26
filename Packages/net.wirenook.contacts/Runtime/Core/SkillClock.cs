namespace Wirenook.SkillChecks
{
    /// <summary>
    /// A check's relationship to time. Progress is never stored as "the value now": it is a value
    /// at a moment plus a rate per second, and whoever wants the value now works it out. That is
    /// what lets one client decide and all the others follow without a stream of numbers: the four
    /// values (progress, rate, moment, latched) change only when something happens.
    ///
    /// Static functions of numbers only, for the reason given in <see cref="SkillRules"/>.
    /// </summary>
    public static class SkillClock
    {
        /// <summary>Nothing is moving it and it is not complete.</summary>
        public const int Idle = 0;

        /// <summary>It is filling.</summary>
        public const int Advancing = 1;

        /// <summary>It is emptying.</summary>
        public const int Regressing = 2;

        /// <summary>It is full, and either held there or latched.</summary>
        public const int Complete = 3;

        public static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }

        /// <summary>
        /// Progress at <paramref name="now"/>, given what it was at <paramref name="stamp"/> and how
        /// fast it was moving. A clock that reads earlier than the stamp (this client's idea of the
        /// time is behind the owner's) gets the stamped value: progress waits, it never runs
        /// backwards.
        /// </summary>
        public static float Extrapolate(float progress, float rate, double stamp, double now)
        {
            double elapsed = now - stamp;
            if (elapsed < 0d) elapsed = 0d;
            return Clamp01((float)(progress + rate * elapsed));
        }

        /// <summary>How long until progress reaches the end it is heading for; negative when it is not heading anywhere.</summary>
        public static double SecondsToEnd(float progress, float rate)
        {
            if (rate > 0f) return (1f - progress) / rate;
            if (rate < 0f) return progress / -rate;
            return -1d;
        }

        /// <summary>What the contacts ask for. Cancelling beats advancing.</summary>
        public static int Drive(bool satisfied, bool cancelled)
        {
            if (cancelled) return Regressing;
            if (satisfied) return Advancing;
            return Idle;
        }

        /// <summary>
        /// The rate that goes with a drive. Advancing and regressing take their rates as sizes (the
        /// sign is theirs); the two drift rates are signed, positive filling. <paramref name="full"/>
        /// chooses between the drifts: a check that is full drifts at its "complete" rate, any
        /// other at its "idle" rate. <paramref name="scale"/> multiplies advancing only.
        /// </summary>
        public static float Rate(int drive, bool full, float advanceRate, float cancelRate, float idleRate, float completeRate, float scale)
        {
            if (drive == Advancing) return (advanceRate < 0f ? -advanceRate : advanceRate) * scale;
            if (drive == Regressing) return cancelRate < 0f ? cancelRate : -cancelRate;
            return full ? completeRate : idleRate;
        }

        /// <summary>A rate that would push past an end is no rate.</summary>
        public static float AtEnds(float progress, float rate)
        {
            if (progress >= 1f && rate > 0f) return 0f;
            if (progress <= 0f && rate < 0f) return 0f;
            return rate;
        }

        /// <summary>Whether a check is latched now: it was, or it latches and has just become full.</summary>
        public static bool Latches(bool latch, bool latched, float progress)
        {
            return latched || (latch && progress >= 1f);
        }

        /// <summary>The rate to go on with from here. A latched check does not move.</summary>
        public static float NextRate(bool latched, int drive, float progress, float advanceRate, float cancelRate, float idleRate, float completeRate, float scale)
        {
            if (latched) return 0f;
            return AtEnds(progress, Rate(drive, progress >= 1f, advanceRate, cancelRate, idleRate, completeRate, scale));
        }

        /// <summary>
        /// The state everyone derives from the same three values, so that nobody has to be told it.
        /// Full and not falling is complete; empty and not rising is idle.
        /// </summary>
        public static int State(float progress, float rate, bool latched)
        {
            if (latched) return Complete;
            if (progress >= 1f && rate >= 0f) return Complete;
            if (progress <= 0f && rate <= 0f) return Idle;
            if (rate > 0f) return Advancing;
            if (rate < 0f) return Regressing;
            return Idle;
        }

        /// <summary>
        /// How much of the advancing rate a contact at that proximity earns. Proximity is 0 at the
        /// edge of the receiver and 1 at its centre. <paramref name="weight"/> says how much it
        /// matters: 0 not at all, 1 entirely (a contact at the very edge then advances nothing).
        /// <paramref name="steps"/> rounds proximity up to that many levels, so that the rate, and
        /// with it what is sent over the network, changes in steps and not with every tremor of a
        /// hand; 0 leaves it smooth.
        /// </summary>
        public static float ProximityScale(float proximity, float weight, int steps)
        {
            float near = Clamp01(proximity);
            if (steps > 0)
            {
                float scaled = near * steps;
                int level = (int)scaled;
                if (level < scaled) level++;
                near = (float)level / steps;
            }
            return 1f - weight + weight * near;
        }
    }
}
