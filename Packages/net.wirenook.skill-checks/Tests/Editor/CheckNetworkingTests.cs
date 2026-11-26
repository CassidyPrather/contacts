using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Wirenook.SkillChecks.Tests
{
    /// <summary>
    /// The promise of the design: the owner sends four values only when the rate or the latch
    /// changes, and everybody else (other clients, late joiners, the next owner) works out the
    /// rest from those four values and their own clock.
    /// </summary>
    public class CheckNetworkingTests
    {
        private const float Tolerance = 0.0001f;

        /// <summary>Fire fills it in four seconds, Cold empties it in two, left alone it falls back in eight.</summary>
        private static CheckSpec Campfire()
        {
            var spec = new CheckSpec
            {
                AdvanceRate = 0.25f,
                CancelRate = 0.5f,
                IdleRate = -0.125f,
                CancelTags = new[] { SkillTags.Cold },
                ResetTags = new[] { SkillTags.Technician },
            };
            return spec.Need(TagGroup.AnyOf(SkillTags.Fire));
        }

        /// <summary>
        /// Walks the owner's clock from one moment to another in eighths of a second, with nothing
        /// happening but the owner looking at it. At every moment, every set of values the owner
        /// has held on the way must give what the owner itself gives: the values from before the
        /// look are what a non-owner still has, the values after it what a late joiner is handed.
        /// </summary>
        private static void AssertEveryoneAgrees(CheckSimulator owner, double from, double to)
        {
            var held = new List<SkillSnapshot>();
            for (double now = from; now <= to; now += 0.125d)
            {
                held.Add(owner.Snapshot);
                owner.Tick(now);
                held.Add(owner.Snapshot);

                foreach (SkillSnapshot snapshot in held)
                {
                    string where = "at " + now + " from the values stamped " + snapshot.Stamp;
                    Assert.AreEqual(owner.Progress(now), snapshot.ProgressAt(now), Tolerance, where);
                    Assert.AreEqual(owner.State(now), snapshot.StateAt(now), where);
                }
            }
        }

        // ---- How little is sent ----

        [Test]
        public void FillingUnderOneSteadyContactCostsThreeSends()
        {
            var check = new CheckSimulator(Campfire());

            // 1: a new check says where it starts.
            Assert.AreEqual(1, check.Sends);

            // 2: the contact enters, the rate goes from nothing to advancing.
            check.Enter(0d, 1, SkillTags.Fire);
            Assert.AreEqual(2, check.Sends);

            // Nothing while it fills, however often the owner looks.
            for (double now = 0.125d; now < 4d; now += 0.125d) check.Tick(now);
            Assert.AreEqual(2, check.Sends);

            // 3: it arrives at full, the rate goes from advancing to nothing.
            check.Tick(4d);
            Assert.AreEqual(3, check.Sends);

            // Nothing while it is held there.
            for (double now = 4.125d; now < 20d; now += 0.125d) check.Tick(now);
            Assert.AreEqual(3, check.Sends);
        }

        [Test]
        public void LatchingCostsNoMoreThanArrivingDoes()
        {
            CheckSpec spec = Campfire();
            spec.Latch = true;
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, SkillTags.Fire);
            for (double now = 0.125d; now < 20d; now += 0.125d) check.Tick(now);

            // The start, the contact, and one send that carries both the stop and the latch.
            Assert.AreEqual(3, check.Sends);
            Assert.IsTrue(check.Snapshot.Latched);
        }

        [Test]
        public void LeavingPartWayAndFallingBackToEmptyCostsTwoMore()
        {
            var check = new CheckSimulator(Campfire());
            int fire = check.Enter(0d, 1, SkillTags.Fire);
            Assert.AreEqual(2, check.Sends);

            // The contact leaves: advancing becomes drifting down.
            check.Exit(2d, fire);
            Assert.AreEqual(3, check.Sends);

            for (double now = 2.125d; now < 6d; now += 0.125d) check.Tick(now);
            Assert.AreEqual(3, check.Sends);

            // It arrives at empty: drifting down becomes nothing.
            check.Tick(6d);
            Assert.AreEqual(4, check.Sends);

            for (double now = 6.125d; now < 20d; now += 0.125d) check.Tick(now);
            Assert.AreEqual(4, check.Sends);
        }

        [Test]
        public void ATickWithNothingChangedSendsNothing()
        {
            var check = new CheckSimulator(Campfire());

            for (double now = 0d; now < 10d; now += 0.125d) check.Tick(now);

            Assert.AreEqual(1, check.Sends);
            Assert.AreEqual(0d, check.Snapshot.Stamp, 0d);
        }

        [Test]
        public void AContactThatChangesNothingSendsNothing()
        {
            var check = new CheckSimulator(Campfire());
            check.Enter(0d, 1, SkillTags.Fire);
            int sends = check.Sends;

            int second = check.Enter(1d, 2, SkillTags.Fire);
            check.Exit(2d, second);
            check.Enter(2.5d, 3, SkillTags.Wind);

            Assert.AreEqual(sends, check.Sends);
            Assert.AreEqual(0d, check.Snapshot.Stamp, 0d);
        }

        [Test]
        public void LeavingAFullCheckThatHoldsSendsNothing()
        {
            var check = new CheckSimulator(Campfire());
            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            int sends = check.Sends;

            check.Exit(5d, fire);
            check.Tick(6d);

            Assert.AreEqual(sends, check.Sends);
            Assert.IsTrue(check.IsComplete(6d));
        }

        [Test]
        public void TheStampIsTheMomentOfTheLastSend()
        {
            var check = new CheckSimulator(Campfire(), 100d);
            Assert.AreEqual(100d, check.Snapshot.Stamp, 0d);

            check.Enter(101.5d, 1, SkillTags.Fire);
            check.Tick(103d);

            Assert.AreEqual(101.5d, check.Snapshot.Stamp, 0d);
            Assert.AreEqual(0f, check.Snapshot.Progress, Tolerance);
            Assert.AreEqual(0.25f, check.Snapshot.Rate, Tolerance);
            Assert.IsFalse(check.Snapshot.Latched);
        }

        [Test]
        public void WhateverTheContactsDoTheOwnerSendsOnlyWhenTheRateOrTheLatchChanges()
        {
            CheckSpec plain = Campfire();
            CheckSpec latching = Campfire();
            latching.Latch = true;
            latching.ResetAfter = 3f;
            CheckSpec fading = Campfire();
            fading.IdleRate = 0f;
            fading.CompleteRate = -0.0625f;

            foreach (CheckSpec spec in new[] { plain, latching, fading })
            {
                var check = new CheckSimulator(spec);
                var random = new Random(20261125);
                var inside = new List<int>();
                double now = 0d;

                for (int step = 0; step < 600; step++)
                {
                    now += 0.125d * random.Next(1, 8);
                    SkillSnapshot before = check.Snapshot;
                    int sends = check.Sends;

                    int what = random.Next(4);
                    if (what == 0)
                    {
                        inside.Add(check.Enter(now, random.Next(3), SkillTags.Fire));
                    }
                    else if (what == 1)
                    {
                        inside.Add(check.Enter(now, random.Next(3), SkillTags.Cold));
                    }
                    else if (what == 2 && inside.Count > 0)
                    {
                        int which = random.Next(inside.Count);
                        check.Exit(now, inside[which]);
                        inside.RemoveAt(which);
                    }
                    else
                    {
                        check.Tick(now);
                    }

                    SkillSnapshot after = check.Snapshot;
                    bool changed = after.Rate != before.Rate || after.Latched != before.Latched;
                    Assert.AreEqual(changed ? sends + 1 : sends, check.Sends, "step " + step);
                    if (!changed)
                    {
                        Assert.AreEqual(before.Stamp, after.Stamp, 0d, "step " + step);
                        Assert.AreEqual(before.Progress, after.Progress, 0f, "step " + step);
                    }
                }
            }
        }

        // ---- Everybody else ----

        [Test]
        public void TheFourValuesAreAllAnyoneNeeds()
        {
            var values = new SkillSnapshot { Progress = 0.25f, Rate = 0.25f, Stamp = 10d, Latched = false };

            Assert.AreEqual(0.25f, values.ProgressAt(10d), Tolerance);
            Assert.AreEqual(0.5f, values.ProgressAt(11d), Tolerance);
            Assert.AreEqual(SkillClock.Advancing, values.StateAt(11d));
            Assert.AreEqual(1f, values.ProgressAt(13d), Tolerance);
            Assert.AreEqual(SkillClock.Complete, values.StateAt(13d));
        }

        [Test]
        public void LatchedValuesAreFullAndCompleteWhateverTheClockSays()
        {
            var values = new SkillSnapshot { Progress = 1f, Rate = 0f, Stamp = 10d, Latched = true };

            Assert.AreEqual(1f, values.ProgressAt(-100d), 0f);
            Assert.AreEqual(1f, values.ProgressAt(10d), 0f);
            Assert.AreEqual(1f, values.ProgressAt(100000d), 0f);
            Assert.AreEqual(SkillClock.Complete, values.StateAt(-100d));
            Assert.AreEqual(SkillClock.Complete, values.StateAt(100000d));
        }

        [Test]
        public void ANonOwnerPredictsCompleteBeforeTheOwnersNextSend()
        {
            var owner = new CheckSimulator(Campfire());
            owner.Enter(0d, 1, SkillTags.Fire);
            SkillSnapshot received = owner.Snapshot;

            // The owner has not looked at its clock since the contact entered.
            Assert.AreEqual(2, owner.Sends);
            Assert.AreEqual(SkillClock.Advancing, received.StateAt(3.875d));
            Assert.AreEqual(1f, received.ProgressAt(4d), Tolerance);
            Assert.AreEqual(SkillClock.Complete, received.StateAt(4d));
            Assert.AreEqual(SkillClock.Complete, received.StateAt(5d));

            // When it does, it says nothing the non-owner had not worked out.
            owner.Tick(5d);
            Assert.AreEqual(3, owner.Sends);
            Assert.AreEqual(owner.Progress(5d), received.ProgressAt(5d), Tolerance);
            Assert.AreEqual(owner.State(5d), received.StateAt(5d));
        }

        [Test]
        public void ANonOwnerPredictsEmptyAndIdleBeforeTheOwnersNextSend()
        {
            var owner = new CheckSimulator(Campfire());
            int fire = owner.Enter(0d, 1, SkillTags.Fire);
            owner.Exit(2d, fire);
            SkillSnapshot received = owner.Snapshot;

            Assert.AreEqual(SkillClock.Regressing, received.StateAt(5.875d));
            Assert.AreEqual(0f, received.ProgressAt(6d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, received.StateAt(6d));

            owner.Tick(7d);
            Assert.AreEqual(owner.Progress(7d), received.ProgressAt(7d), Tolerance);
            Assert.AreEqual(owner.State(7d), received.StateAt(7d));
        }

        [Test]
        public void ANonOwnerSeesWhatTheOwnerSeesAtEveryMoment()
        {
            var owner = new CheckSimulator(Campfire());

            int fire = owner.Enter(0d, 1, SkillTags.Fire);
            AssertEveryoneAgrees(owner, 0d, 2d);

            owner.Exit(2d, fire);
            AssertEveryoneAgrees(owner, 2d, 3d);

            // From 0.375 at 3 it is full at 5.5, and held there.
            fire = owner.Enter(3d, 1, SkillTags.Fire);
            AssertEveryoneAgrees(owner, 3d, 10d);

            int cold = owner.Enter(10d, 2, SkillTags.Cold);
            AssertEveryoneAgrees(owner, 10d, 11d);

            // Cold alone takes it the rest of the way to empty at 12.
            owner.Exit(11d, fire);
            AssertEveryoneAgrees(owner, 11d, 14d);

            owner.Exit(14d, cold);
            AssertEveryoneAgrees(owner, 14d, 16d);
        }

        [Test]
        public void ANonOwnerFollowsAFullCheckLeftAloneAllTheWayDown()
        {
            // Falls from full at its complete rate, though its idle rate says "hold": the owner
            // looking at its clock on the way must not send anything a non-owner did not expect.
            CheckSpec spec = new CheckSpec { AdvanceRate = 1f, CompleteRate = -0.5f }
                .Need(TagGroup.AnyOf(SkillTags.Fire));
            var owner = new CheckSimulator(spec);

            int fire = owner.Enter(0d, 1, SkillTags.Fire);
            AssertEveryoneAgrees(owner, 0d, 3d);

            owner.Exit(3d, fire);
            AssertEveryoneAgrees(owner, 3d, 8d);
            Assert.AreEqual(0f, owner.Progress(8d), Tolerance);
        }

        [Test]
        public void SomeoneJoiningLateWithValuesTakenAtAnyTimeSeesTheSame()
        {
            CheckSpec spec = Campfire();
            spec.Latch = true;
            var owner = new CheckSimulator(spec);

            // Fills and latches at 4.
            int fire = owner.Enter(0d, 1, SkillTags.Fire);
            AssertEveryoneAgrees(owner, 0d, 6d);

            owner.Exit(6d, fire);
            AssertEveryoneAgrees(owner, 6d, 8d);

            int key = owner.Enter(8d, 9, SkillTags.Technician);
            AssertEveryoneAgrees(owner, 8d, 9d);
            owner.Exit(9d, key);

            // Half way, then left to fall back to empty at 15.
            fire = owner.Enter(9d, 1, SkillTags.Fire);
            AssertEveryoneAgrees(owner, 9d, 11d);

            owner.Exit(11d, fire);
            AssertEveryoneAgrees(owner, 11d, 17d);
        }

        // ---- Clocks that disagree ----

        /// <summary>An owner whose last send says: a quarter full at 2, rising a quarter a second, so full at 5.</summary>
        private static CheckSimulator RisingFromAQuarterAtTwo()
        {
            CheckSpec spec = Campfire();
            spec.IdleRate = 0f;
            var owner = new CheckSimulator(spec);
            int fire = owner.Enter(0d, 1, SkillTags.Fire);
            owner.Exit(1d, fire);
            owner.Enter(2d, 1, SkillTags.Fire);
            return owner;
        }

        [Test]
        public void AClockBehindTheOwnersNeverSeesLessThanTheStampedValueNorMoreThanTheOwner()
        {
            CheckSimulator owner = RisingFromAQuarterAtTwo();
            SkillSnapshot received = owner.Snapshot;
            Assert.AreEqual(0.25f, received.Progress, Tolerance);
            Assert.AreEqual(2d, received.Stamp, 0d);

            for (double now = 2d; now <= 7d; now += 0.125d)
            {
                float behind = received.ProgressAt(now - 0.5d);

                Assert.IsTrue(behind >= received.Progress - Tolerance, "below the stamped value at " + now);
                Assert.IsTrue(behind <= owner.Progress(now) + Tolerance, "ahead of the owner at " + now);
            }
        }

        [Test]
        public void AClockAheadOfTheOwnersSeesAtMostRateTimesSkewFurther()
        {
            CheckSimulator owner = RisingFromAQuarterAtTwo();
            SkillSnapshot received = owner.Snapshot;

            for (double now = 2d; now <= 7d; now += 0.125d)
            {
                float ahead = received.ProgressAt(now + 0.5d);

                Assert.IsTrue(ahead >= owner.Progress(now) - Tolerance, "behind the owner at " + now);
                Assert.IsTrue(ahead <= owner.Progress(now) + received.Rate * 0.5f + Tolerance, "too far ahead at " + now);
            }
        }

        [Test]
        public void OnAFallingCheckASkewedClockIsOffByNoMoreThanRateTimesSkew()
        {
            var owner = new CheckSimulator(Campfire());
            int fire = owner.Enter(0d, 1, SkillTags.Fire);
            owner.Exit(3d, fire);
            SkillSnapshot received = owner.Snapshot;
            Assert.AreEqual(0.75f, received.Progress, Tolerance);
            Assert.AreEqual(-0.125f, received.Rate, Tolerance);

            for (double now = 3d; now <= 11d; now += 0.125d)
            {
                float behind = received.ProgressAt(now - 0.5d);
                float ahead = received.ProgressAt(now + 0.5d);
                float owners = owner.Progress(now);

                Assert.IsTrue(behind <= received.Progress + Tolerance, "above the stamped value at " + now);
                Assert.IsTrue(behind >= owners - Tolerance, "the late clock has fallen further than the owner at " + now);
                Assert.IsTrue(ahead <= owners + Tolerance, "the early clock has fallen less than the owner at " + now);
                Assert.IsTrue(ahead >= owners + received.Rate * 0.5f - Tolerance, "too far ahead at " + now);
            }
        }

        [Test]
        public void OnceTheCheckHasArrivedEveryClockAgrees()
        {
            CheckSimulator owner = RisingFromAQuarterAtTwo();
            SkillSnapshot received = owner.Snapshot;

            Assert.AreEqual(1f, received.ProgressAt(6d - 0.5d), Tolerance);
            Assert.AreEqual(1f, received.ProgressAt(6d), Tolerance);
            Assert.AreEqual(1f, received.ProgressAt(6d + 0.5d), Tolerance);
            Assert.AreEqual(SkillClock.Complete, received.StateAt(6d - 0.5d));
            Assert.AreEqual(SkillClock.Complete, received.StateAt(6d + 0.5d));
        }

        // ---- A new owner ----

        [Test]
        public void ANewOwnerSeeingTheSameContactsCarriesOnAsTheFirstWouldHave()
        {
            CheckSpec spec = Campfire();
            var first = new CheckSimulator(spec);
            first.Enter(0d, 1, SkillTags.Fire);

            var second = new CheckSimulator(spec, 1.5d);
            second.Enter(1.5d, 1, SkillTags.Fire);
            second.Adopt(1.5d, first.Snapshot);

            Assert.AreEqual(0.375f, second.Progress(1.5d), Tolerance);
            for (double now = 1.5d; now <= 6d; now += 0.125d)
            {
                first.Tick(now);
                second.Tick(now);
                Assert.AreEqual(first.Progress(now), second.Progress(now), Tolerance, "at " + now);
                Assert.AreEqual(first.State(now), second.State(now), "at " + now);
            }
            Assert.IsTrue(second.IsComplete(6d));
        }

        [Test]
        public void ANewOwnerWhoSeesNothingDifferentSendsNothing()
        {
            CheckSpec spec = Campfire();
            var first = new CheckSimulator(spec);
            first.Enter(0d, 1, SkillTags.Fire);

            var second = new CheckSimulator(spec, 1.5d);
            second.Enter(1.5d, 1, SkillTags.Fire);
            int sends = second.Sends;
            second.Adopt(1.5d, first.Snapshot);

            // The values everyone already has are still right, so they stay as they are.
            Assert.AreEqual(sends, second.Sends);
            Assert.AreEqual(0d, second.Snapshot.Stamp, 0d);
            Assert.AreEqual(0f, second.Snapshot.Progress, Tolerance);
            Assert.AreEqual(0.25f, second.Snapshot.Rate, Tolerance);
            Assert.IsFalse(second.Snapshot.Latched);
        }

        [Test]
        public void ANewOwnerWhoSeesSomethingDifferentSendsOnceFromWhereTheCheckIs()
        {
            CheckSpec spec = Campfire();
            var first = new CheckSimulator(spec);
            first.Enter(0d, 1, SkillTags.Fire);

            var second = new CheckSimulator(spec, 1.5d);
            int sends = second.Sends;
            second.Adopt(1.5d, first.Snapshot);

            Assert.AreEqual(sends + 1, second.Sends);
            Assert.AreEqual(1.5d, second.Snapshot.Stamp, 0d);
            Assert.AreEqual(0.375f, second.Snapshot.Progress, Tolerance);
            Assert.AreEqual(-0.125f, second.Snapshot.Rate, Tolerance);
        }

        [Test]
        public void ANewOwnerOfALatchedCheckLeavesItsStampAlone()
        {
            CheckSpec spec = Campfire();
            spec.Latch = true;
            var first = new CheckSimulator(spec);
            first.Enter(0d, 1, SkillTags.Fire);
            first.Tick(4d);

            var second = new CheckSimulator(spec, 9d);
            int sends = second.Sends;
            second.Adopt(9d, first.Snapshot);

            Assert.AreEqual(sends, second.Sends);
            Assert.AreEqual(4d, second.Snapshot.Stamp, 0d);
            Assert.IsTrue(second.Snapshot.Latched);
        }

        [Test]
        public void ANewOwnerSeeingNoContactsStopsACheckThatHolds()
        {
            CheckSpec spec = Campfire();
            spec.IdleRate = 0f;
            var first = new CheckSimulator(spec);
            first.Enter(0d, 1, SkillTags.Fire);

            var second = new CheckSimulator(spec, 2d);
            second.Adopt(2d, first.Snapshot);

            Assert.AreEqual(0.5f, second.Progress(2d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, second.State(2d));
            Assert.AreEqual(0.5f, second.Progress(10d), Tolerance);
        }

        [Test]
        public void ANewOwnerSeeingNoContactsLetsACheckThatDriftsFallBack()
        {
            CheckSpec spec = Campfire();
            var first = new CheckSimulator(spec);
            first.Enter(0d, 1, SkillTags.Fire);

            var second = new CheckSimulator(spec, 2d);
            second.Adopt(2d, first.Snapshot);

            Assert.AreEqual(0.5f, second.Progress(2d), Tolerance);
            Assert.AreEqual(SkillClock.Regressing, second.State(2d));
            Assert.AreEqual(0.25f, second.Progress(4d), Tolerance);
            Assert.AreEqual(0f, second.Progress(6d), Tolerance);
        }

        [Test]
        public void AnOwnerWhoseContactsAreClearedCarriesOnAsOneSeeingNone()
        {
            var check = new CheckSimulator(Campfire());
            check.Enter(0d, 1, SkillTags.Fire);
            int sends = check.Sends;

            check.ClearContacts();
            Assert.AreEqual(sends, check.Sends);
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);

            check.Adopt(2d, check.Snapshot);

            Assert.AreEqual(SkillClock.Regressing, check.State(2d));
            Assert.AreEqual(0.25f, check.Progress(4d), Tolerance);
        }

        [Test]
        public void ANewOwnerHonoursAnArrivalItsPredecessorNeverSent()
        {
            // Everyone has seen it complete since 4. The first owner left without having looked; the
            // second must not undo that, though it sees no contact.
            CheckSpec spec = Campfire();
            spec.Latch = true;
            var first = new CheckSimulator(spec);
            first.Enter(0d, 1, SkillTags.Fire);
            Assert.IsFalse(first.Snapshot.Latched);

            var second = new CheckSimulator(spec, 6d);
            second.Adopt(6d, first.Snapshot);
            second.Tick(20d);

            Assert.IsTrue(second.Snapshot.Latched);
            Assert.IsTrue(second.IsComplete(20d));
            Assert.AreEqual(1f, second.Progress(20d), Tolerance);
        }

        [Test]
        public void ANewOwnerOfALatchedCheckKeepsItLatched()
        {
            CheckSpec spec = Campfire();
            spec.Latch = true;
            var first = new CheckSimulator(spec);
            first.Enter(0d, 1, SkillTags.Fire);
            first.Tick(4d);

            var second = new CheckSimulator(spec, 6d);
            second.Enter(6d, 2, SkillTags.Cold);
            second.Adopt(6d, first.Snapshot);
            second.Tick(50d);

            Assert.IsTrue(second.Snapshot.Latched);
            Assert.IsTrue(second.IsComplete(50d));
            Assert.AreEqual(1f, second.Progress(50d), Tolerance);
        }

        [Test]
        public void ANewOwnerResetsALatchedCheckCountingFromWhenItLatched()
        {
            CheckSpec spec = Campfire();
            spec.Latch = true;
            spec.ResetAfter = 10f;
            var first = new CheckSimulator(spec);
            int fire = first.Enter(0d, 1, SkillTags.Fire);
            first.Tick(4d);
            first.Exit(5d, fire);
            Assert.AreEqual(4d, first.Snapshot.Stamp, 0d);

            var second = new CheckSimulator(spec, 9d);
            second.Adopt(9d, first.Snapshot);

            second.Tick(13.875d);
            Assert.IsTrue(second.Snapshot.Latched);
            Assert.IsTrue(second.IsComplete(13.875d));

            second.Tick(14d);
            Assert.IsFalse(second.Snapshot.Latched);
            Assert.AreEqual(0f, second.Progress(14d), Tolerance);
        }

        [Test]
        public void ASecondChangeOfOwnerStillCountsFromWhenTheCheckLatched()
        {
            CheckSpec spec = Campfire();
            spec.Latch = true;
            spec.ResetAfter = 10f;
            var first = new CheckSimulator(spec);
            first.Enter(0d, 1, SkillTags.Fire);
            first.Tick(4d);

            var second = new CheckSimulator(spec, 7d);
            second.Adopt(7d, first.Snapshot);
            var third = new CheckSimulator(spec, 11d);
            third.Adopt(11d, second.Snapshot);

            third.Tick(13.875d);
            Assert.IsTrue(third.Snapshot.Latched);
            third.Tick(14d);
            Assert.IsFalse(third.Snapshot.Latched);
        }

        [Test]
        public void ANewOwnerArrivingAfterTheResetTimeResetsAtOnce()
        {
            CheckSpec spec = Campfire();
            spec.Latch = true;
            spec.ResetAfter = 10f;
            var first = new CheckSimulator(spec);
            int fire = first.Enter(0d, 1, SkillTags.Fire);
            first.Tick(4d);
            first.Exit(5d, fire);

            var second = new CheckSimulator(spec, 20d);
            second.Adopt(20d, first.Snapshot);

            Assert.IsFalse(second.Snapshot.Latched);
            Assert.AreEqual(0f, second.Progress(20d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, second.State(20d));
        }

        [Test]
        public void ALateJoinerOfALatchedCheckSeesItCompleteHoweverLateTheyJoin()
        {
            CheckSpec spec = Campfire();
            spec.Latch = true;
            var owner = new CheckSimulator(spec);
            int fire = owner.Enter(0d, 1, SkillTags.Fire);
            owner.Tick(4d);
            owner.Exit(5d, fire);
            owner.Enter(6d, 2, SkillTags.Cold);

            SkillSnapshot handed = owner.Snapshot;

            Assert.IsTrue(handed.Latched);
            Assert.AreEqual(1f, handed.ProgressAt(3600d), Tolerance);
            Assert.AreEqual(SkillClock.Complete, handed.StateAt(3600d));
        }
    }
}
