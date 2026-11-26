using System;
using NUnit.Framework;

namespace Wirenook.SkillChecks.Tests
{
    public class SkillClockTests
    {
        private const float Tolerance = 0.0001f;

        // ---- Extrapolate ----

        [Test]
        public void ProgressIsWhatItWasPlusRateTimesTime()
        {
            Assert.AreEqual(0.5f, SkillClock.Extrapolate(0.25f, 0.125f, 10d, 12d), Tolerance);
        }

        [Test]
        public void FallingProgressIsWhatItWasLessRateTimesTime()
        {
            Assert.AreEqual(0.25f, SkillClock.Extrapolate(0.75f, -0.25f, 10d, 12d), Tolerance);
        }

        [Test]
        public void AtTheStampProgressIsTheStampedValue()
        {
            Assert.AreEqual(0.25f, SkillClock.Extrapolate(0.25f, 0.125f, 10d, 10d), Tolerance);
        }

        [Test]
        public void ProgressStopsAtFull()
        {
            Assert.AreEqual(1f, SkillClock.Extrapolate(0.5f, 0.25f, 0d, 2d), Tolerance);
            Assert.AreEqual(1f, SkillClock.Extrapolate(0.5f, 0.25f, 0d, 1000d), 0f);
        }

        [Test]
        public void ProgressStopsAtEmpty()
        {
            Assert.AreEqual(0f, SkillClock.Extrapolate(0.5f, -0.25f, 0d, 2d), Tolerance);
            Assert.AreEqual(0f, SkillClock.Extrapolate(0.5f, -0.25f, 0d, 1000d), 0f);
        }

        [Test]
        public void WithNoRateProgressStaysWhereItWas()
        {
            Assert.AreEqual(0.375f, SkillClock.Extrapolate(0.375f, 0f, 0d, 0d), Tolerance);
            Assert.AreEqual(0.375f, SkillClock.Extrapolate(0.375f, 0f, 0d, 1000000d), Tolerance);
        }

        [Test]
        public void AClockBehindTheOwnersWaitsAndNeverRunsBackwards()
        {
            Assert.AreEqual(0.5f, SkillClock.Extrapolate(0.5f, 0.25f, 10d, 9d), Tolerance);
            Assert.AreEqual(0.5f, SkillClock.Extrapolate(0.5f, -0.25f, 10d, 9d), Tolerance);
            Assert.AreEqual(0.5f, SkillClock.Extrapolate(0.5f, 0.25f, 10d, -1000d), Tolerance);
        }

        [Test]
        public void AStampedValueOutsideTheEndsIsBroughtInside()
        {
            Assert.AreEqual(1f, SkillClock.Extrapolate(1.5f, 0f, 0d, 0d), 0f);
            Assert.AreEqual(0f, SkillClock.Extrapolate(-0.5f, 0f, 0d, 0d), 0f);
        }

        [Test]
        public void HoursIntoAnInstanceHalfASecondIsStillHalfASecond()
        {
            // Network time is large; the difference of two large doubles must not lose the fraction.
            Assert.AreEqual(0.25f, SkillClock.Extrapolate(0f, 0.5f, 360000d, 360000.5d), Tolerance);
        }

        [Test]
        public void Clamp01KeepsWhatIsInsideAndPinsWhatIsNot()
        {
            Assert.AreEqual(0f, SkillClock.Clamp01(-2f), 0f);
            Assert.AreEqual(0f, SkillClock.Clamp01(0f), 0f);
            Assert.AreEqual(0.3f, SkillClock.Clamp01(0.3f), 0f);
            Assert.AreEqual(1f, SkillClock.Clamp01(1f), 0f);
            Assert.AreEqual(1f, SkillClock.Clamp01(7f), 0f);
        }

        // ---- SecondsToEnd ----

        [Test]
        public void ARisingCheckIsTheRestOfTheWayFromFull()
        {
            Assert.AreEqual(3d, SkillClock.SecondsToEnd(0.25f, 0.25f), 0.0001d);
        }

        [Test]
        public void AFallingCheckIsItsProgressFromEmpty()
        {
            Assert.AreEqual(0.5d, SkillClock.SecondsToEnd(0.25f, -0.5f), 0.0001d);
        }

        [Test]
        public void AStillCheckIsNotHeadingAnywhere()
        {
            Assert.IsTrue(SkillClock.SecondsToEnd(0.25f, 0f) < 0d);
            Assert.IsTrue(SkillClock.SecondsToEnd(1f, 0f) < 0d);
        }

        [Test]
        public void ACheckAlreadyAtTheEndItHeadsForIsThereInNoTime()
        {
            Assert.AreEqual(0d, SkillClock.SecondsToEnd(1f, 0.5f), 0.0001d);
            Assert.AreEqual(0d, SkillClock.SecondsToEnd(0f, -0.5f), 0.0001d);
        }

        [Test]
        public void ExtrapolatingForTheSecondsToEndArrivesAtTheEnd()
        {
            double up = SkillClock.SecondsToEnd(0.25f, 0.125f);
            double down = SkillClock.SecondsToEnd(0.25f, -0.125f);

            Assert.AreEqual(1f, SkillClock.Extrapolate(0.25f, 0.125f, 5d, 5d + up), Tolerance);
            Assert.AreEqual(0f, SkillClock.Extrapolate(0.25f, -0.125f, 5d, 5d + down), Tolerance);
        }

        // ---- Drive ----

        [Test]
        public void CancelBeatsAdvance()
        {
            Assert.AreEqual(SkillClock.Regressing, SkillClock.Drive(true, true));
        }

        [Test]
        public void SatisfiedAndNotCancelledAdvances()
        {
            Assert.AreEqual(SkillClock.Advancing, SkillClock.Drive(true, false));
        }

        [Test]
        public void CancelledRegressesEvenWhenNotSatisfied()
        {
            Assert.AreEqual(SkillClock.Regressing, SkillClock.Drive(false, true));
        }

        [Test]
        public void NeitherSatisfiedNorCancelledIsIdle()
        {
            Assert.AreEqual(SkillClock.Idle, SkillClock.Drive(false, false));
        }

        // ---- Rate ----

        [Test]
        public void TheAdvanceRateIsASizeWhateverSignItIsGiven()
        {
            Assert.AreEqual(0.5f, SkillClock.Rate(SkillClock.Advancing, false, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
            Assert.AreEqual(0.5f, SkillClock.Rate(SkillClock.Advancing, false, -0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
        }

        [Test]
        public void TheCancelRateIsASizeWhateverSignItIsGiven()
        {
            Assert.AreEqual(-2f, SkillClock.Rate(SkillClock.Regressing, false, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
            Assert.AreEqual(-2f, SkillClock.Rate(SkillClock.Regressing, false, 0.5f, -2f, -0.1f, -0.2f, 1f), Tolerance);
        }

        [Test]
        public void TheDriftRatesKeepTheirSign()
        {
            Assert.AreEqual(-0.1f, SkillClock.Rate(SkillClock.Idle, false, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
            Assert.AreEqual(0.1f, SkillClock.Rate(SkillClock.Idle, false, 0.5f, 2f, 0.1f, -0.2f, 1f), Tolerance);
            Assert.AreEqual(-0.2f, SkillClock.Rate(SkillClock.Idle, true, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
            Assert.AreEqual(0.2f, SkillClock.Rate(SkillClock.Idle, true, 0.5f, 2f, -0.1f, 0.2f, 1f), Tolerance);
        }

        [Test]
        public void AFullCheckDriftsAtItsCompleteRateAndAnyOtherAtItsIdleRate()
        {
            Assert.AreEqual(-0.2f, SkillClock.Rate(SkillClock.Idle, true, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
            Assert.AreEqual(-0.1f, SkillClock.Rate(SkillClock.Idle, false, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
        }

        [Test]
        public void BeingFullDoesNotChangeTheDrivenRates()
        {
            Assert.AreEqual(0.5f, SkillClock.Rate(SkillClock.Advancing, true, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
            Assert.AreEqual(-2f, SkillClock.Rate(SkillClock.Regressing, true, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
        }

        [Test]
        public void ScaleMultipliesAdvancingOnly()
        {
            Assert.AreEqual(0.125f, SkillClock.Rate(SkillClock.Advancing, false, 0.5f, 2f, -0.1f, -0.2f, 0.25f), Tolerance);
            Assert.AreEqual(-2f, SkillClock.Rate(SkillClock.Regressing, false, 0.5f, 2f, -0.1f, -0.2f, 0.25f), Tolerance);
            Assert.AreEqual(-0.1f, SkillClock.Rate(SkillClock.Idle, false, 0.5f, 2f, -0.1f, -0.2f, 0.25f), Tolerance);
            Assert.AreEqual(-0.2f, SkillClock.Rate(SkillClock.Idle, true, 0.5f, 2f, -0.1f, -0.2f, 0.25f), Tolerance);
        }

        // ---- AtEnds ----

        [Test]
        public void ARateThatWouldPushPastFullIsNoRate()
        {
            Assert.AreEqual(0f, SkillClock.AtEnds(1f, 0.5f), 0f);
        }

        [Test]
        public void ARateThatWouldPushPastEmptyIsNoRate()
        {
            Assert.AreEqual(0f, SkillClock.AtEnds(0f, -0.5f), 0f);
        }

        [Test]
        public void ARateLeadingAwayFromAnEndIsKept()
        {
            Assert.AreEqual(-0.5f, SkillClock.AtEnds(1f, -0.5f), 0f);
            Assert.AreEqual(0.5f, SkillClock.AtEnds(0f, 0.5f), 0f);
        }

        [Test]
        public void BetweenTheEndsEveryRateIsKept()
        {
            Assert.AreEqual(0.5f, SkillClock.AtEnds(0.999f, 0.5f), 0f);
            Assert.AreEqual(-0.5f, SkillClock.AtEnds(0.001f, -0.5f), 0f);
            Assert.AreEqual(0f, SkillClock.AtEnds(0.5f, 0f), 0f);
        }

        // ---- Latches ----

        [Test]
        public void ALatchingCheckLatchesWhenItBecomesFull()
        {
            Assert.IsTrue(SkillClock.Latches(true, false, 1f));
        }

        [Test]
        public void ALatchingCheckThatIsNotFullIsNotLatched()
        {
            Assert.IsFalse(SkillClock.Latches(true, false, 0.999f));
        }

        [Test]
        public void ACheckThatDoesNotLatchIsNotLatchedByBeingFull()
        {
            Assert.IsFalse(SkillClock.Latches(false, false, 1f));
        }

        [Test]
        public void ALatchedCheckStaysLatchedWhateverItsProgress()
        {
            Assert.IsTrue(SkillClock.Latches(true, true, 0f));
            Assert.IsTrue(SkillClock.Latches(false, true, 0.5f));
        }

        // ---- NextRate ----

        [Test]
        public void ALatchedCheckDoesNotMove()
        {
            Assert.AreEqual(0f, SkillClock.NextRate(true, SkillClock.Advancing, 0.5f, 0.5f, 2f, -0.1f, -0.2f, 1f), 0f);
            Assert.AreEqual(0f, SkillClock.NextRate(true, SkillClock.Regressing, 1f, 0.5f, 2f, -0.1f, -0.2f, 1f), 0f);
            Assert.AreEqual(0f, SkillClock.NextRate(true, SkillClock.Idle, 1f, 0.5f, 2f, -0.1f, -0.2f, 1f), 0f);
        }

        [Test]
        public void AnAdvancingCheckGoesOnAtTheScaledAdvanceRate()
        {
            Assert.AreEqual(0.25f, SkillClock.NextRate(false, SkillClock.Advancing, 0.5f, 0.5f, 2f, -0.1f, -0.2f, 0.5f), Tolerance);
        }

        [Test]
        public void AnAdvancingCheckThatIsFullStops()
        {
            Assert.AreEqual(0f, SkillClock.NextRate(false, SkillClock.Advancing, 1f, 0.5f, 2f, -0.1f, -0.2f, 1f), 0f);
        }

        [Test]
        public void ARegressingCheckGoesOnAtTheCancelRateEvenFromFull()
        {
            Assert.AreEqual(-2f, SkillClock.NextRate(false, SkillClock.Regressing, 0.5f, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
            Assert.AreEqual(-2f, SkillClock.NextRate(false, SkillClock.Regressing, 1f, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
        }

        [Test]
        public void ARegressingCheckThatIsEmptyStops()
        {
            Assert.AreEqual(0f, SkillClock.NextRate(false, SkillClock.Regressing, 0f, 0.5f, 2f, -0.1f, -0.2f, 1f), 0f);
        }

        [Test]
        public void AnIdleCheckDriftsAtTheRateThatGoesWithWhetherItIsFull()
        {
            Assert.AreEqual(-0.1f, SkillClock.NextRate(false, SkillClock.Idle, 0.5f, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
            Assert.AreEqual(-0.2f, SkillClock.NextRate(false, SkillClock.Idle, 1f, 0.5f, 2f, -0.1f, -0.2f, 1f), Tolerance);
        }

        [Test]
        public void AnIdleCheckDoesNotDriftPastAnEnd()
        {
            Assert.AreEqual(0f, SkillClock.NextRate(false, SkillClock.Idle, 0f, 0.5f, 2f, -0.1f, -0.2f, 1f), 0f);
            Assert.AreEqual(0f, SkillClock.NextRate(false, SkillClock.Idle, 1f, 0.5f, 2f, 0.1f, 0.2f, 1f), 0f);
        }

        // ---- State ----

        [Test]
        public void ALatchedCheckIsCompleteWhateverElse()
        {
            Assert.AreEqual(SkillClock.Complete, SkillClock.State(1f, 0f, true));
            Assert.AreEqual(SkillClock.Complete, SkillClock.State(0.25f, -0.5f, true));
            Assert.AreEqual(SkillClock.Complete, SkillClock.State(0f, 0f, true));
        }

        [Test]
        public void FullAndNotFallingIsComplete()
        {
            Assert.AreEqual(SkillClock.Complete, SkillClock.State(1f, 0f, false));
            Assert.AreEqual(SkillClock.Complete, SkillClock.State(1f, 0.5f, false));
        }

        [Test]
        public void FullButFallingIsRegressing()
        {
            Assert.AreEqual(SkillClock.Regressing, SkillClock.State(1f, -0.5f, false));
        }

        [Test]
        public void EmptyAndNotRisingIsIdle()
        {
            Assert.AreEqual(SkillClock.Idle, SkillClock.State(0f, 0f, false));
            Assert.AreEqual(SkillClock.Idle, SkillClock.State(0f, -0.5f, false));
        }

        [Test]
        public void EmptyButRisingIsAdvancing()
        {
            Assert.AreEqual(SkillClock.Advancing, SkillClock.State(0f, 0.5f, false));
        }

        [Test]
        public void BetweenTheEndsTheRateSaysWhichWay()
        {
            Assert.AreEqual(SkillClock.Advancing, SkillClock.State(0.5f, 0.5f, false));
            Assert.AreEqual(SkillClock.Regressing, SkillClock.State(0.5f, -0.5f, false));
            Assert.AreEqual(SkillClock.Idle, SkillClock.State(0.5f, 0f, false));
        }

        // ---- ProximityScale ----

        [Test]
        public void WithNoWeightProximityDoesNotMatter()
        {
            Assert.AreEqual(1f, SkillClock.ProximityScale(0f, 0f, 5), Tolerance);
            Assert.AreEqual(1f, SkillClock.ProximityScale(0.3f, 0f, 5), Tolerance);
            Assert.AreEqual(1f, SkillClock.ProximityScale(1f, 0f, 0), Tolerance);
        }

        [Test]
        public void WithFullWeightAndNoStepsTheScaleIsTheProximity()
        {
            Assert.AreEqual(0f, SkillClock.ProximityScale(0f, 1f, 0), Tolerance);
            Assert.AreEqual(0.37f, SkillClock.ProximityScale(0.37f, 1f, 0), Tolerance);
            Assert.AreEqual(1f, SkillClock.ProximityScale(1f, 1f, 0), Tolerance);
        }

        [Test]
        public void StepsRoundProximityUp()
        {
            Assert.AreEqual(0.2f, SkillClock.ProximityScale(0.01f, 1f, 5), Tolerance);
            Assert.AreEqual(0.6f, SkillClock.ProximityScale(0.5f, 1f, 5), Tolerance);
            Assert.AreEqual(1f, SkillClock.ProximityScale(0.81f, 1f, 5), Tolerance);
        }

        [Test]
        public void AProximityExactlyOnAStepStaysOnIt()
        {
            // Halves, quarters, eighths and sixteenths are exact as floats. Other fractions are not:
            // the float nearest to 7/13 lies a hair above it, and so, rightly, earns the eighth level.
            foreach (int steps in new[] { 1, 2, 4, 8, 16 })
            {
                for (int level = 0; level <= steps; level++)
                {
                    float proximity = (float)level / steps;
                    Assert.AreEqual(proximity, SkillClock.ProximityScale(proximity, 1f, steps), 0f,
                        "level " + level + " of " + steps);
                }
            }
        }

        [Test]
        public void SteppingNeverEarnsLessThanTheProximityNorAWholeStepMore()
        {
            for (int steps = 1; steps <= 20; steps++)
            {
                for (int i = 0; i <= 97; i++)
                {
                    float proximity = i / 97f;
                    float scale = SkillClock.ProximityScale(proximity, 1f, steps);
                    string where = proximity + " in " + steps + " steps";

                    Assert.IsTrue(scale >= proximity - Tolerance, where);
                    Assert.IsTrue(scale <= proximity + 1f / steps + Tolerance, where);
                    Assert.AreEqual((float)Math.Round(scale * steps), scale * steps, 0.001f, where);
                }
            }
        }

        [Test]
        public void EveryProximityWithinOneStepEarnsTheSame()
        {
            float low = SkillClock.ProximityScale(0.41f, 1f, 5);
            float mid = SkillClock.ProximityScale(0.5f, 1f, 5);
            float high = SkillClock.ProximityScale(0.59f, 1f, 5);

            Assert.AreEqual(low, mid, 0f);
            Assert.AreEqual(mid, high, 0f);
        }

        [Test]
        public void AtTheVeryEdgeFullWeightEarnsNothingEvenInSteps()
        {
            Assert.AreEqual(0f, SkillClock.ProximityScale(0f, 1f, 5), 0f);
        }

        [Test]
        public void OneStepMeansAnythingInsideTheEdgeEarnsEverything()
        {
            Assert.AreEqual(1f, SkillClock.ProximityScale(0.01f, 1f, 1), Tolerance);
            Assert.AreEqual(1f, SkillClock.ProximityScale(1f, 1f, 1), Tolerance);
        }

        [Test]
        public void ProximityOutsideItsRangeIsBroughtInside()
        {
            Assert.AreEqual(0f, SkillClock.ProximityScale(-3f, 1f, 0), Tolerance);
            Assert.AreEqual(1f, SkillClock.ProximityScale(3f, 1f, 0), Tolerance);
            Assert.AreEqual(0f, SkillClock.ProximityScale(-3f, 1f, 5), Tolerance);
            Assert.AreEqual(1f, SkillClock.ProximityScale(3f, 1f, 5), Tolerance);
        }

        [Test]
        public void PartWeightLeavesTheRestOfTheRateUntouched()
        {
            // Weight 0.5: half the rate is earned whatever the distance, the other half by proximity.
            Assert.AreEqual(0.5f, SkillClock.ProximityScale(0f, 0.5f, 0), Tolerance);
            Assert.AreEqual(0.75f, SkillClock.ProximityScale(0.5f, 0.5f, 0), Tolerance);
            Assert.AreEqual(1f, SkillClock.ProximityScale(1f, 0.5f, 0), Tolerance);
            Assert.AreEqual(0.8f, SkillClock.ProximityScale(0.5f, 0.5f, 5), Tolerance);
        }
    }
}
