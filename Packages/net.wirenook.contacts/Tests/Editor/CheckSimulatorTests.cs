using System;
using NUnit.Framework;

namespace Wirenook.SkillChecks.Tests
{
    /// <summary>
    /// What touches a check and how fast it then moves: filling, falling back, cancelling, several
    /// contacts, proximity and signals. Time is driven by hand; every rate is a power of two so
    /// that the expected values are exact.
    /// </summary>
    public class CheckSimulatorTests
    {
        private const float Tolerance = 0.0001f;

        /// <summary>Fire fills it in four seconds; Cold empties it in two.</summary>
        private static CheckSpec Campfire()
        {
            return new CheckSpec { AdvanceRate = 0.25f, CancelRate = 0.5f, CancelTags = new[] { SkillTags.Cold } }
                .Need(TagGroup.AnyOf(SkillTags.Fire));
        }

        // ---- Filling and falling back ----

        [Test]
        public void ANewCheckIsEmptyAndIdle()
        {
            var check = new CheckSimulator(Campfire());

            Assert.AreEqual(0f, check.Progress(0d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(0d));
            Assert.AreEqual(0f, check.Progress(100d), Tolerance);
            Assert.IsFalse(check.IsComplete(100d));
        }

        [Test]
        public void ACheckStartsWhereItsSpecSays()
        {
            CheckSpec half = Campfire();
            half.StartProgress = 0.5f;
            CheckSpec beyond = Campfire();
            beyond.StartProgress = 3f;

            Assert.AreEqual(0.5f, new CheckSimulator(half).Progress(10d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, new CheckSimulator(half).State(10d));
            Assert.AreEqual(1f, new CheckSimulator(beyond).Progress(10d), Tolerance);
            Assert.IsTrue(new CheckSimulator(beyond).IsComplete(10d));
        }

        [Test]
        public void AFireContactFillsTheCampfireAtTheAdvanceRate()
        {
            var check = new CheckSimulator(Campfire());

            check.Enter(0d, 1, SkillTags.Fire);

            Assert.AreEqual(0.25f, check.Progress(1d), Tolerance);
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
            Assert.AreEqual(SkillClock.Advancing, check.State(2d));
            Assert.AreEqual(1f, check.Progress(4d), Tolerance);
        }

        [Test]
        public void TheFillStartsWhenTheContactEntersNotWhenTheCheckWasMade()
        {
            var check = new CheckSimulator(Campfire(), 100d);

            check.Enter(110d, 1, SkillTags.Fire);

            Assert.AreEqual(0f, check.Progress(110d), Tolerance);
            Assert.AreEqual(0.5f, check.Progress(112d), Tolerance);
        }

        [Test]
        public void AFilledCampfireIsCompleteAndStaysFullWhileHeld()
        {
            var check = new CheckSimulator(Campfire());

            check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Tick(10d);

            Assert.IsTrue(check.IsComplete(4d));
            Assert.IsTrue(check.IsComplete(10d));
            Assert.AreEqual(1f, check.Progress(10d), Tolerance);
        }

        [Test]
        public void AContactWithNoTagTheCheckKnowsDoesNothing()
        {
            var check = new CheckSimulator(Campfire());

            check.Enter(0d, 1, SkillTags.Wind, SkillTags.Torso);

            Assert.AreEqual(0f, check.Progress(5d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(5d));
        }

        [Test]
        public void LeftPartWayWithAFallingIdleRateItFallsBack()
        {
            CheckSpec spec = Campfire();
            spec.IdleRate = -0.125f;
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Exit(2d, fire);

            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
            Assert.AreEqual(SkillClock.Regressing, check.State(2d));
            Assert.AreEqual(0.25f, check.Progress(4d), Tolerance);
            Assert.AreEqual(0f, check.Progress(6d), Tolerance);
            check.Tick(6d);
            Assert.AreEqual(0f, check.Progress(8d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(8d));
        }

        [Test]
        public void LeftPartWayWithNoIdleRateItHolds()
        {
            var check = new CheckSimulator(Campfire());

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Exit(2d, fire);
            check.Tick(50d);

            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
            Assert.AreEqual(0.5f, check.Progress(100d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(100d));
        }

        [Test]
        public void AContactThatReturnsCarriesOnFromWhereTheCheckIs()
        {
            var check = new CheckSimulator(Campfire());

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Exit(2d, fire);
            check.Enter(10d, 1, SkillTags.Fire);

            Assert.AreEqual(0.5f, check.Progress(10d), Tolerance);
            Assert.AreEqual(0.75f, check.Progress(11d), Tolerance);
            Assert.AreEqual(SkillClock.Advancing, check.State(11d));
        }

        [Test]
        public void ACheckWithNoGroupsMovesOnlyByItsOwnDrift()
        {
            var check = new CheckSimulator(new CheckSpec { IdleRate = 0.25f });

            check.Enter(0d, 1, SkillTags.Fire);

            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
            check.Tick(4d);
            Assert.AreEqual(1f, check.Progress(4d), Tolerance);
            Assert.IsTrue(check.IsComplete(4d));
        }

        [Test]
        public void TakingOutAContactThatIsNotInsideChangesNothing()
        {
            var check = new CheckSimulator(Campfire());
            int fire = check.Enter(0d, 1, SkillTags.Fire);
            int wind = check.Enter(0d, 1, SkillTags.Wind);
            int sends = check.Sends;

            check.Exit(1d, 12345);
            check.Exit(1d, wind);

            Assert.AreEqual(sends, check.Sends);
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);

            check.Exit(2d, fire);
            check.Exit(3d, fire);

            Assert.AreEqual(0.5f, check.Progress(10d), Tolerance);
        }

        // ---- Cancelling ----

        [Test]
        public void WithFireAndColdBothInsideItRegressesAtTheCancelRate()
        {
            var check = new CheckSimulator(Campfire());

            check.Enter(0d, 1, SkillTags.Fire);
            check.Enter(2d, 2, SkillTags.Cold);

            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
            Assert.AreEqual(SkillClock.Regressing, check.State(2d));
            Assert.AreEqual(0.25f, check.Progress(2.5d), Tolerance);
            Assert.AreEqual(0f, check.Progress(3d), Tolerance);
        }

        [Test]
        public void WhenTheCancelTagLeavesItAdvancesAgain()
        {
            var check = new CheckSimulator(Campfire());

            check.Enter(0d, 1, SkillTags.Fire);
            int cold = check.Enter(2d, 2, SkillTags.Cold);
            check.Exit(2.5d, cold);

            Assert.AreEqual(0.25f, check.Progress(2.5d), Tolerance);
            Assert.AreEqual(SkillClock.Advancing, check.State(2.5d));
            Assert.AreEqual(0.5f, check.Progress(3.5d), Tolerance);
        }

        [Test]
        public void ACancelTagEmptiesACheckNobodyIsAdvancing()
        {
            CheckSpec spec = Campfire();
            spec.StartProgress = 1f;
            var check = new CheckSimulator(spec);

            check.Enter(0d, 2, SkillTags.Cold);

            Assert.AreEqual(SkillClock.Regressing, check.State(0d));
            Assert.AreEqual(0.5f, check.Progress(1d), Tolerance);
            check.Tick(2d);
            Assert.AreEqual(0f, check.Progress(5d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(5d));
        }

        [Test]
        public void OneContactBringingAWantedTagAndACancelTagRegresses()
        {
            CheckSpec spec = Campfire();
            spec.StartProgress = 0.5f;
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, SkillTags.Fire, SkillTags.Cold);

            Assert.AreEqual(SkillClock.Regressing, check.State(0d));
            Assert.AreEqual(0.25f, check.Progress(0.5d), Tolerance);
        }

        [Test]
        public void ACancelTagBringsDownAFullCheckThatDoesNotLatch()
        {
            var check = new CheckSimulator(Campfire());

            check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Enter(5d, 2, SkillTags.Cold);

            Assert.IsFalse(check.Snapshot.Latched);
            Assert.IsFalse(check.IsComplete(5d));
            Assert.AreEqual(SkillClock.Regressing, check.State(5d));
            Assert.AreEqual(0.5f, check.Progress(6d), Tolerance);
        }

        // ---- Several contacts ----

        [Test]
        public void OfTwoContactsWithTheSameTagOneMayLeave()
        {
            var check = new CheckSimulator(Campfire());

            int first = check.Enter(0d, 1, SkillTags.Fire);
            int second = check.Enter(0d, 2, SkillTags.Fire);
            check.Exit(1d, first);

            Assert.AreEqual(SkillClock.Advancing, check.State(2d));
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);

            check.Exit(2d, second);

            Assert.AreEqual(SkillClock.Idle, check.State(3d));
            Assert.AreEqual(0.5f, check.Progress(3d), Tolerance);
        }

        [Test]
        public void TwoDifferentTagsNeedsBoth()
        {
            CheckSpec spec = new CheckSpec { AdvanceRate = 0.25f }
                .Need(TagGroup.DifferentOf(2, SkillTags.Fire, SkillTags.Hot, SkillTags.Wind));
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            Assert.AreEqual(SkillClock.Idle, check.State(2d));
            Assert.AreEqual(0f, check.Progress(2d), Tolerance);

            check.Enter(2d, 1, SkillTags.Hot);
            Assert.AreEqual(SkillClock.Advancing, check.State(3d));
            Assert.AreEqual(0.5f, check.Progress(4d), Tolerance);

            check.Exit(4d, fire);
            Assert.AreEqual(SkillClock.Idle, check.State(6d));
            Assert.AreEqual(0.5f, check.Progress(6d), Tolerance);
        }

        [Test]
        public void TwoContactsWithTheSameTagAreNotTwoDifferentTags()
        {
            CheckSpec spec = new CheckSpec { AdvanceRate = 0.25f }
                .Need(TagGroup.DifferentOf(2, SkillTags.Fire, SkillTags.Hot, SkillTags.Wind));
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, SkillTags.Fire);
            check.Enter(0d, 2, SkillTags.Fire);

            Assert.AreEqual(0f, check.Progress(4d), Tolerance);
        }

        [Test]
        public void OneContactWithTwoTagsIsTwoDifferentTags()
        {
            CheckSpec spec = new CheckSpec { AdvanceRate = 0.25f }
                .Need(TagGroup.DifferentOf(2, SkillTags.Fire, SkillTags.Hot, SkillTags.Wind));
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, SkillTags.Wind, SkillTags.Fire);

            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
        }

        [Test]
        public void AGroupOfSourcesCountsPeopleNotContacts()
        {
            CheckSpec spec = new CheckSpec { AdvanceRate = 0.25f }
                .Need(TagGroup.SourcesOf(2, SkillTags.HandL, SkillTags.HandR));
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, SkillTags.HandL);
            check.Enter(0d, 1, SkillTags.HandR);
            Assert.AreEqual(SkillClock.Idle, check.State(2d));
            Assert.AreEqual(0f, check.Progress(2d), Tolerance);

            int other = check.Enter(2d, 2, SkillTags.HandR);
            Assert.AreEqual(SkillClock.Advancing, check.State(3d));
            Assert.AreEqual(0.5f, check.Progress(4d), Tolerance);

            check.Exit(4d, other);
            Assert.AreEqual(SkillClock.Idle, check.State(6d));
            Assert.AreEqual(0.5f, check.Progress(6d), Tolerance);
        }

        [Test]
        public void APersonStillCountsWhileAnyOfTheirContactsIsInside()
        {
            CheckSpec spec = new CheckSpec { AdvanceRate = 0.25f }
                .Need(TagGroup.SourcesOf(2, SkillTags.HandL, SkillTags.HandR));
            var check = new CheckSimulator(spec);

            int left = check.Enter(0d, 1, SkillTags.HandL);
            check.Enter(0d, 1, SkillTags.HandR);
            check.Enter(0d, 2, SkillTags.HandL);
            check.Exit(1d, left);

            Assert.AreEqual(SkillClock.Advancing, check.State(2d));
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
        }

        [Test]
        public void SeveralGroupsAreAllNeededAtOnce()
        {
            CheckSpec spec = new CheckSpec { AdvanceRate = 0.25f }
                .Need(TagGroup.AnyOf(SkillTags.Fire))
                .Need(TagGroup.AnyOf(SkillTags.Wet, SkillTags.Water));
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            Assert.AreEqual(0f, check.Progress(2d), Tolerance);

            check.Enter(2d, 2, SkillTags.Water);
            Assert.AreEqual(0.5f, check.Progress(4d), Tolerance);

            check.Exit(4d, fire);
            Assert.AreEqual(0.5f, check.Progress(6d), Tolerance);
        }

        // ---- Proximity ----

        /// <summary>Fills in two seconds from the centre; proximity matters entirely, in quarters.</summary>
        private static CheckSpec Forge()
        {
            return new CheckSpec { AdvanceRate = 0.5f, ProximityWeight = 1f, ProximitySteps = 4, ResetTags = new[] { SkillTags.Technician } }
                .Need(TagGroup.AnyOf(SkillTags.Fire));
        }

        [Test]
        public void WithNoProximityWeightAContactAtTheEdgeAdvancesAtTheFullRate()
        {
            CheckSpec spec = Forge();
            spec.ProximityWeight = 0f;
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, 0f, SkillTags.Fire);

            Assert.AreEqual(0.5f, check.Snapshot.Rate, Tolerance);
            Assert.AreEqual(0.5f, check.Progress(1d), Tolerance);
        }

        [Test]
        public void AContactEnteringWithoutAProximityIsAtTheCentre()
        {
            var check = new CheckSimulator(Forge());

            check.Enter(0d, 1, SkillTags.Fire);

            Assert.AreEqual(0.5f, check.Snapshot.Rate, Tolerance);
        }

        [Test]
        public void AtHalfProximityAContactAdvancesAtHalfRate()
        {
            var check = new CheckSimulator(Forge());

            check.Enter(0d, 1, 0.5f, SkillTags.Fire);

            Assert.AreEqual(0.25f, check.Snapshot.Rate, Tolerance);
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
        }

        [Test]
        public void ProximityIsRoundedUpToTheNextStep()
        {
            // In fifths, a half is between two steps and earns the upper one: three fifths.
            CheckSpec spec = Forge();
            spec.ProximitySteps = 5;
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, 0.5f, SkillTags.Fire);

            Assert.AreEqual(0.3f, check.Snapshot.Rate, Tolerance);
            Assert.AreEqual(0.3f, check.Progress(1d), Tolerance);
        }

        [Test]
        public void MovingCloserRaisesTheRateFromThere()
        {
            var check = new CheckSimulator(Forge());

            int fire = check.Enter(0d, 1, 0.5f, SkillTags.Fire);
            check.Move(2d, fire, 1f);

            Assert.AreEqual(0.5f, check.Snapshot.Rate, Tolerance);
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
            Assert.AreEqual(0.75f, check.Progress(2.5d), Tolerance);
        }

        [Test]
        public void MovingWithinOneStepSendsNothing()
        {
            var check = new CheckSimulator(Forge());
            int fire = check.Enter(0d, 1, 0.3f, SkillTags.Fire);
            int sends = check.Sends;

            check.Move(0.5d, fire, 0.45f);
            check.Move(1d, fire, 0.5f);
            check.Move(1.5d, fire, 0.26f);

            Assert.AreEqual(sends, check.Sends);
            Assert.AreEqual(0.25f, check.Snapshot.Rate, Tolerance);
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
        }

        [Test]
        public void MovingToAnotherStepSendsOnce()
        {
            var check = new CheckSimulator(Forge());
            int fire = check.Enter(0d, 1, 0.5f, SkillTags.Fire);
            int sends = check.Sends;

            check.Move(1d, fire, 0.6f);
            check.Move(1.25d, fire, 0.7f);

            Assert.AreEqual(sends + 1, check.Sends);
            Assert.AreEqual(0.375f, check.Snapshot.Rate, Tolerance);
        }

        [Test]
        public void TheNearestWantedContactSetsThePace()
        {
            var check = new CheckSimulator(Forge());

            check.Enter(0d, 1, 0.25f, SkillTags.Fire);
            Assert.AreEqual(0.125f, check.Snapshot.Rate, Tolerance);

            check.Enter(0d, 2, 0.75f, SkillTags.Fire);
            Assert.AreEqual(0.375f, check.Snapshot.Rate, Tolerance);
        }

        [Test]
        public void WhenTheNearestLeavesTheNextNearestSetsThePace()
        {
            var check = new CheckSimulator(Forge());

            int near = check.Enter(0d, 1, 1f, SkillTags.Fire);
            check.Enter(0d, 2, 0.5f, SkillTags.Fire);
            check.Exit(1d, near);

            Assert.AreEqual(0.25f, check.Snapshot.Rate, Tolerance);
            Assert.AreEqual(0.5f, check.Progress(1d), Tolerance);
            Assert.AreEqual(0.75f, check.Progress(2d), Tolerance);
        }

        [Test]
        public void AContactThatCountsTowardsNoGroupDoesNotSetThePace()
        {
            var check = new CheckSimulator(Forge());

            check.Enter(0d, 9, 1f, SkillTags.Technician);
            check.Enter(0d, 1, 0.5f, SkillTags.Fire);

            Assert.AreEqual(0.25f, check.Snapshot.Rate, Tolerance);
        }

        [Test]
        public void AtTheVeryEdgeWithFullWeightNothingAdvances()
        {
            var check = new CheckSimulator(Forge());

            check.Enter(0d, 1, 0f, SkillTags.Fire);

            Assert.AreEqual(0f, check.Snapshot.Rate, 0f);
            Assert.AreEqual(0f, check.Progress(10d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(10d));
        }

        [Test]
        public void MovingAContactThatIsNotInsideChangesNothing()
        {
            var check = new CheckSimulator(Forge());
            check.Enter(0d, 1, 0.5f, SkillTags.Fire);
            int sends = check.Sends;

            check.Move(1d, 12345, 1f);

            Assert.AreEqual(sends, check.Sends);
            Assert.AreEqual(0.25f, check.Snapshot.Rate, Tolerance);
        }

        // ---- Signals ----

        /// <summary>Needs Fire, and another check ("@other") to be complete.</summary>
        private static CheckSpec SecondLock()
        {
            return new CheckSpec { AdvanceRate = 0.25f }
                .Need(TagGroup.AnyOf(SkillTags.Fire))
                .Need(TagGroup.AnyOf("@other"))
                .Signal(SignalSpec.WhenComplete("@other"));
        }

        [Test]
        public void AGroupNeedingASignalWaitsForIt()
        {
            var check = new CheckSimulator(SecondLock());

            check.Enter(0d, 1, SkillTags.Fire);
            Assert.AreEqual(SkillClock.Idle, check.State(2d));
            Assert.AreEqual(0f, check.Progress(2d), Tolerance);

            check.SetSignal(2d, "@other", true);
            Assert.AreEqual(SkillClock.Advancing, check.State(3d));
            Assert.AreEqual(0.5f, check.Progress(4d), Tolerance);
        }

        [Test]
        public void WhenTheSignalGoesTheCheckStopsAdvancing()
        {
            var check = new CheckSimulator(SecondLock());

            check.Enter(0d, 1, SkillTags.Fire);
            check.SetSignal(0d, "@other", true);
            check.SetSignal(2d, "@other", false);

            Assert.AreEqual(SkillClock.Idle, check.State(8d));
            Assert.AreEqual(0.5f, check.Progress(8d), Tolerance);
        }

        [Test]
        public void ASignalWithoutTheContactIsNotEnoughEither()
        {
            var check = new CheckSimulator(SecondLock());

            check.SetSignal(0d, "@other", true);

            Assert.AreEqual(0f, check.Progress(4d), Tolerance);
        }

        [Test]
        public void AContactCannotBringASignal()
        {
            var check = new CheckSimulator(SecondLock());

            check.Enter(0d, 1, SkillTags.Fire, "@other");
            check.Enter(0d, 2, "@other");

            Assert.AreEqual(SkillClock.Idle, check.State(4d));
            Assert.AreEqual(0f, check.Progress(4d), Tolerance);
        }

        [Test]
        public void AContactNamingOnlyASignalIsNoContactAtAll()
        {
            var check = new CheckSimulator(SecondLock());
            int sends = check.Sends;

            int handle = check.Enter(0d, 2, "@other");
            check.Exit(1d, handle);

            Assert.AreEqual(sends, check.Sends);
        }

        [Test]
        public void ASignalAloneCanSatisfyACheckAndEarnsTheFullRate()
        {
            // Proximity is a contact's; with no wanted contact inside there is nothing to scale by.
            CheckSpec spec = new CheckSpec { AdvanceRate = 0.25f, ProximityWeight = 1f }
                .Need(TagGroup.AnyOf("@other"))
                .Signal(new SignalSpec("@other", 0.5f, 1f));
            var check = new CheckSimulator(spec);

            check.SetSignal(0d, "@other", true);

            Assert.AreEqual(0.25f, check.Snapshot.Rate, Tolerance);
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
        }

        [Test]
        public void ASignalCountsAsOneSourceOfItsOwn()
        {
            CheckSpec spec = new CheckSpec { AdvanceRate = 0.25f }
                .Need(TagGroup.SourcesOf(2, SkillTags.Torso, "@other"))
                .Signal(SignalSpec.WhenComplete("@other"));
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, SkillTags.Torso);
            Assert.AreEqual(0f, check.Progress(2d), Tolerance);

            check.SetSignal(2d, "@other", true);
            Assert.AreEqual(0.5f, check.Progress(4d), Tolerance);
        }

        [Test]
        public void SettingASignalToWhatItAlreadyIsSendsNothing()
        {
            var check = new CheckSimulator(SecondLock());
            check.Enter(0d, 1, SkillTags.Fire);
            check.SetSignal(0d, "@other", true);
            int sends = check.Sends;

            check.SetSignal(1d, "@other", true);

            Assert.AreEqual(sends, check.Sends);
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
        }

        [Test]
        public void SettingASignalTheCheckDoesNotDefineIsRefused()
        {
            var check = new CheckSimulator(SecondLock());

            Assert.Throws<ArgumentException>(() => check.SetSignal(0d, "@nowhere", true));
            Assert.Throws<ArgumentException>(() => check.SetSignal(0d, SkillTags.Fire, true));
        }
    }
}
