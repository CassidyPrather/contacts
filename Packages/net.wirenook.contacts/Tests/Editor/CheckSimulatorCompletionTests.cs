using NUnit.Framework;

namespace Wirenook.SkillChecks.Tests
{
    /// <summary>
    /// What happens at full: latching and resetting, checks that do not stay complete by
    /// themselves, and the master keys that complete or reset outright.
    /// </summary>
    public class CheckSimulatorCompletionTests
    {
        private const float Tolerance = 0.0001f;

        /// <summary>Fire fills it in four seconds and it then stays; left earlier it falls back in eight.</summary>
        private static CheckSpec Beacon()
        {
            var spec = new CheckSpec
            {
                AdvanceRate = 0.25f,
                CancelRate = 0.5f,
                IdleRate = -0.125f,
                Latch = true,
                CancelTags = new[] { SkillTags.Cold },
                CompleteTags = new[] { SkillTags.GameMaster },
                ResetTags = new[] { SkillTags.Technician },
            };
            return spec.Need(TagGroup.AnyOf(SkillTags.Fire));
        }

        // ---- Latching ----

        [Test]
        public void ALatchingCheckLatchesWhenItArrivesAtFull()
        {
            var check = new CheckSimulator(Beacon());

            check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(3.5d);
            Assert.IsFalse(check.Snapshot.Latched);

            check.Tick(4d);
            Assert.IsTrue(check.Snapshot.Latched);
            Assert.AreEqual(0f, check.Snapshot.Rate, 0f);
            Assert.IsTrue(check.IsComplete(4d));
        }

        [Test]
        public void OnceLatchedTheContactLeavingChangesNothing()
        {
            var check = new CheckSimulator(Beacon());

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Exit(5d, fire);
            check.Tick(50d);

            Assert.IsTrue(check.Snapshot.Latched);
            Assert.IsTrue(check.IsComplete(50d));
            Assert.AreEqual(1f, check.Progress(50d), Tolerance);
        }

        [Test]
        public void OnceLatchedACancelTagChangesNothing()
        {
            var check = new CheckSimulator(Beacon());

            check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Enter(5d, 2, SkillTags.Cold);
            check.Tick(10d);

            Assert.IsTrue(check.Snapshot.Latched);
            Assert.IsTrue(check.IsComplete(10d));
            Assert.AreEqual(1f, check.Progress(10d), Tolerance);
        }

        [Test]
        public void ItLatchesEvenWhenTheOwnerFirstLooksAsTheContactLeaves()
        {
            var check = new CheckSimulator(Beacon());

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Exit(6d, fire);

            Assert.IsTrue(check.Snapshot.Latched);
            Assert.AreEqual(1f, check.Progress(100d), Tolerance);
        }

        [Test]
        public void ItLatchesEvenWhenACancelTagIsTheFirstThingAfterItFilled()
        {
            var check = new CheckSimulator(Beacon());

            check.Enter(0d, 1, SkillTags.Fire);
            check.Enter(6d, 2, SkillTags.Cold);

            Assert.IsTrue(check.Snapshot.Latched);
            Assert.AreEqual(1f, check.Progress(100d), Tolerance);
        }

        [Test]
        public void ACheckLeftBeforeItIsFullDoesNotLatch()
        {
            var check = new CheckSimulator(Beacon());

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Exit(2d, fire);
            check.Tick(3d);

            Assert.IsFalse(check.Snapshot.Latched);
            Assert.AreEqual(0.375f, check.Progress(3d), Tolerance);
        }

        [Test]
        public void ACheckThatDoesNotLatchIsNotLatchedAtFull()
        {
            CheckSpec spec = Beacon();
            spec.Latch = false;
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);

            Assert.IsFalse(check.Snapshot.Latched);
            Assert.IsTrue(check.IsComplete(4d));
        }

        [Test]
        public void ResetUnlatchesAndEmpties()
        {
            var check = new CheckSimulator(Beacon());

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Exit(4.5d, fire);
            check.Reset(5d);

            Assert.IsFalse(check.Snapshot.Latched);
            Assert.AreEqual(0f, check.Progress(5d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(5d));
            Assert.AreEqual(0f, check.Progress(10d), Tolerance);
        }

        [Test]
        public void AResetWithTheContactStillInsideStartsTheFillOver()
        {
            var check = new CheckSimulator(Beacon());

            check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Reset(5d);

            Assert.AreEqual(0f, check.Progress(5d), Tolerance);
            Assert.AreEqual(SkillClock.Advancing, check.State(6d));
            Assert.AreEqual(0.5f, check.Progress(7d), Tolerance);

            check.Tick(9d);
            Assert.IsTrue(check.Snapshot.Latched);
        }

        [Test]
        public void ALatchedCheckResetsItselfAfterItsResetTime()
        {
            CheckSpec spec = Beacon();
            spec.ResetAfter = 10f;
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Exit(5d, fire);

            check.Tick(13.875d);
            Assert.IsTrue(check.Snapshot.Latched);
            Assert.IsTrue(check.IsComplete(13.875d));

            check.Tick(14d);
            Assert.IsFalse(check.Snapshot.Latched);
            Assert.AreEqual(0f, check.Progress(14d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(14d));
        }

        [Test]
        public void AfterResettingItselfItCanBeFilledAndLatchedAgain()
        {
            CheckSpec spec = Beacon();
            spec.ResetAfter = 10f;
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Exit(5d, fire);
            check.Tick(14d);
            check.Enter(20d, 1, SkillTags.Fire);
            check.Tick(24d);

            Assert.IsTrue(check.Snapshot.Latched);
            Assert.AreEqual(24d, check.Snapshot.Stamp, 0.0001d);
        }

        [Test]
        public void ALatchedCheckResetsOnlyWhenItsOwnerLooksAtTheClock()
        {
            CheckSpec spec = Beacon();
            spec.ResetAfter = 10f;
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);

            // Nobody ticks: what was sent still says latched, however late it is read.
            Assert.IsTrue(check.IsComplete(1000d));
            Assert.AreEqual(1f, check.Progress(1000d), Tolerance);
        }

        [Test]
        public void WithNoResetTimeALatchedCheckStaysLatched()
        {
            var check = new CheckSimulator(Beacon());

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Exit(5d, fire);
            check.Tick(1000000d);

            Assert.IsTrue(check.Snapshot.Latched);
            Assert.IsTrue(check.IsComplete(1000000d));
        }

        [Test]
        public void TheResetTimeCountsFromTheOwnersLookThatFoundTheCheckFull()
        {
            // Pinned as found: the check was full at 4, but its owner first looked at 6, and the
            // ten seconds run from there.
            CheckSpec spec = Beacon();
            spec.ResetAfter = 10f;
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(6d);
            check.Exit(7d, fire);

            Assert.AreEqual(6d, check.Snapshot.Stamp, 0.0001d);
            check.Tick(15d);
            Assert.IsTrue(check.Snapshot.Latched);
            check.Tick(16d);
            Assert.IsFalse(check.Snapshot.Latched);
        }

        // ---- Not latching: complete only while held ----

        /// <summary>Lit in a second; let go of, it goes out in two.</summary>
        private static CheckSpec Brazier()
        {
            return new CheckSpec { AdvanceRate = 1f, CompleteRate = -0.5f, IdleRate = -0.5f }
                .Need(TagGroup.AnyOf(SkillTags.Fire));
        }

        [Test]
        public void ABrazierIsFullWhileHeld()
        {
            var check = new CheckSimulator(Brazier());

            check.Enter(0d, 1, SkillTags.Fire);

            for (int second = 1; second <= 10; second++)
            {
                check.Tick(second);
                Assert.IsTrue(check.IsComplete(second), "at " + second);
                Assert.AreEqual(1f, check.Progress(second), Tolerance, "at " + second);
            }
        }

        [Test]
        public void ABrazierFallsWhenReleased()
        {
            CheckSpec spec = Brazier();
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(1d);
            check.Exit(3d, fire);

            Assert.IsFalse(check.IsComplete(3d));
            Assert.AreEqual(SkillClock.Regressing, check.State(3d));
            check.Tick(3.5d);
            Assert.AreEqual(0.75f, check.Progress(3.5d), Tolerance);
            check.Tick(4d);
            Assert.AreEqual(0.5f, check.Progress(4d), Tolerance);
            check.Tick(3d + spec.SecondsToFade);
            Assert.AreEqual(0f, check.Progress(3d + spec.SecondsToFade), Tolerance);
            check.Tick(6d);
            Assert.AreEqual(SkillClock.Idle, check.State(6d));
        }

        [Test]
        public void ABrazierRelitOnTheWayDownFillsAgain()
        {
            var check = new CheckSimulator(Brazier());

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(1d);
            check.Exit(3d, fire);
            check.Enter(4d, 1, SkillTags.Fire);

            Assert.AreEqual(0.5f, check.Progress(4d), Tolerance);
            Assert.AreEqual(SkillClock.Advancing, check.State(4d));
            Assert.AreEqual(0.75f, check.Progress(4.25d), Tolerance);
            Assert.IsTrue(check.IsComplete(4.5d));
        }

        [Test]
        public void WithNoCompleteRateAFullCheckStaysFullWhenReleased()
        {
            CheckSpec spec = Brazier();
            spec.CompleteRate = 0f;
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(1d);
            check.Exit(3d, fire);
            check.Tick(10d);

            Assert.IsFalse(check.Snapshot.Latched);
            Assert.IsTrue(check.IsComplete(10d));
            Assert.AreEqual(1f, check.Progress(10d), Tolerance);
        }

        [Test]
        public void AFullCheckLeftAloneFadesAtItsCompleteRateAllTheWayHoweverOftenItsOwnerLooks()
        {
            // The idle rate says "hold", but this check was full when it was left: it goes on at
            // the complete rate until it is empty, SecondsToFade later, and only then holds.
            CheckSpec spec = Brazier();
            spec.IdleRate = 0f;
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(1d);
            check.Exit(3d, fire);
            int sends = check.Sends;

            for (double now = 3.125d; now < 5d; now += 0.125d)
            {
                check.Tick(now);
                Assert.AreEqual((float)(1d - 0.5d * (now - 3d)), check.Progress(now), Tolerance, "at " + now);
                Assert.AreEqual(SkillClock.Regressing, check.State(now), "at " + now);
            }
            Assert.AreEqual(sends, check.Sends);

            check.Tick(3d + spec.SecondsToFade);
            Assert.AreEqual(0f, check.Progress(5d), Tolerance);
            Assert.AreEqual(sends + 1, check.Sends);

            check.Tick(20d);
            Assert.AreEqual(0f, check.Progress(20d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(20d));
        }

        [Test]
        public void AFadeFromFullGivesWayToTheIdleRateWhenAContactMakesTheOwnerLook()
        {
            // Pinned as found. The complete rate is chosen while the check is full. A contact that
            // comes or goes on the way down, even one that drives nothing, makes the owner choose
            // again, and below full that is the idle rate: here, "hold".
            CheckSpec spec = new CheckSpec { AdvanceRate = 1f, CompleteRate = -0.5f }
                .Need(TagGroup.DifferentOf(2, SkillTags.Fire, SkillTags.Hot));
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            int hot = check.Enter(0d, 1, SkillTags.Hot);
            check.Tick(1d);
            check.Exit(3d, fire);
            check.Exit(3d, hot);
            Assert.AreEqual(0.75f, check.Progress(3.5d), Tolerance);
            Assert.AreEqual(0f, check.Progress(5d), Tolerance);

            check.Enter(3.5d, 2, SkillTags.Fire);

            Assert.AreEqual(0.75f, check.Progress(5d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(5d));
        }

        // ---- Master keys ----

        [Test]
        public void ACompleteTagCompletesAtOnce()
        {
            CheckSpec spec = Beacon();
            spec.Latch = false;
            spec.IdleRate = 0f;
            var check = new CheckSimulator(spec);

            check.Enter(1d, 9, SkillTags.GameMaster);

            Assert.AreEqual(1f, check.Progress(1d), Tolerance);
            Assert.IsTrue(check.IsComplete(1d));
            Assert.IsFalse(check.Snapshot.Latched);
            Assert.IsTrue(check.IsComplete(10d));
        }

        [Test]
        public void ACompleteTagLatchesACheckThatLatches()
        {
            var check = new CheckSimulator(Beacon());

            int key = check.Enter(1d, 9, SkillTags.GameMaster);
            check.Exit(2d, key);
            check.Tick(10d);

            Assert.IsTrue(check.Snapshot.Latched);
            Assert.IsTrue(check.IsComplete(10d));
        }

        [Test]
        public void AResetTagResetsAtOnce()
        {
            CheckSpec spec = Beacon();
            spec.IdleRate = 0f;
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Exit(2d, fire);
            Assert.AreEqual(0.5f, check.Progress(3d), Tolerance);

            check.Enter(3d, 9, SkillTags.Technician);

            Assert.AreEqual(0f, check.Progress(3d), Tolerance);
            Assert.AreEqual(SkillClock.Idle, check.State(3d));
        }

        [Test]
        public void AResetTagUnlatches()
        {
            var check = new CheckSimulator(Beacon());

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Exit(4.5d, fire);
            check.Enter(5d, 9, SkillTags.Technician);

            Assert.IsFalse(check.Snapshot.Latched);
            Assert.IsFalse(check.IsComplete(5d));
            Assert.AreEqual(0f, check.Progress(5d), Tolerance);
        }

        [Test]
        public void AResetPutsTheCheckBackWhereItStarts()
        {
            CheckSpec spec = Beacon();
            spec.IdleRate = 0f;
            spec.StartProgress = 0.25f;
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Exit(2d, fire);
            Assert.AreEqual(0.75f, check.Progress(2d), Tolerance);

            check.Enter(3d, 9, SkillTags.Technician);

            Assert.AreEqual(0.25f, check.Progress(3d), Tolerance);
            Assert.AreEqual(0.25f, check.Progress(10d), Tolerance);
        }

        [Test]
        public void AResetKeyWithTheWantedContactStillInsideStartsTheFillOver()
        {
            var check = new CheckSimulator(Beacon());

            check.Enter(0d, 1, SkillTags.Fire);
            check.Enter(2d, 9, SkillTags.Technician);

            Assert.AreEqual(0f, check.Progress(2d), Tolerance);
            Assert.AreEqual(SkillClock.Advancing, check.State(3d));
            Assert.AreEqual(0.5f, check.Progress(4d), Tolerance);
        }

        [Test]
        public void ATagInBothListsToggles()
        {
            CheckSpec spec = Beacon();
            spec.CompleteTags = new[] { SkillTags.GameMaster };
            spec.ResetTags = new[] { SkillTags.GameMaster };
            var check = new CheckSimulator(spec);

            int key = check.Enter(0d, 9, SkillTags.GameMaster);
            Assert.IsTrue(check.IsComplete(0d));
            check.Exit(1d, key);
            Assert.IsTrue(check.IsComplete(1d));

            key = check.Enter(2d, 9, SkillTags.GameMaster);
            Assert.IsFalse(check.IsComplete(2d));
            Assert.AreEqual(0f, check.Progress(2d), Tolerance);
            check.Exit(3d, key);

            check.Enter(4d, 9, SkillTags.GameMaster);
            Assert.IsTrue(check.IsComplete(4d));
        }

        [Test]
        public void AToggleKeyResetsACheckThatFilledSinceItsOwnerLastLooked()
        {
            // Full at 4, and nothing has happened since the fire entered: the key at 7 must still
            // find it complete, and so reset it. The fire is still inside and starts over.
            CheckSpec spec = Beacon();
            spec.CompleteTags = new[] { SkillTags.GameMaster };
            spec.ResetTags = new[] { SkillTags.GameMaster };
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, SkillTags.Fire);
            check.Enter(7d, 9, SkillTags.GameMaster);

            Assert.IsFalse(check.Snapshot.Latched);
            Assert.IsFalse(check.IsComplete(7d));
            Assert.AreEqual(0f, check.Progress(7d), Tolerance);
            Assert.AreEqual(SkillClock.Advancing, check.State(7.5d));
        }

        [Test]
        public void ACompleteTagDoesNotCountTowardsTheGroups()
        {
            // Not latching and falling when left: the key fills it, but being there does not hold it.
            CheckSpec spec = Beacon();
            spec.Latch = false;
            spec.CompleteRate = -0.5f;
            spec.IdleRate = -0.5f;
            var check = new CheckSimulator(spec);

            check.Enter(0d, 9, SkillTags.GameMaster);

            Assert.AreEqual(0, check.Compiled.GroupMasks[0] & check.Compiled.CompleteMask);
            Assert.AreEqual(1f, check.Progress(0d), Tolerance);
            Assert.AreEqual(SkillClock.Regressing, check.State(0d));
            Assert.AreEqual(0.5f, check.Progress(1d), Tolerance);
        }

        [Test]
        public void AResetTagDoesNotCountTowardsTheGroups()
        {
            var check = new CheckSimulator(Beacon());

            check.Enter(0d, 9, SkillTags.Technician);

            Assert.AreEqual(0, check.Compiled.GroupMasks[0] & check.Compiled.ResetMask);
            Assert.AreEqual(SkillClock.Idle, check.State(1d));
            Assert.AreEqual(0f, check.Progress(10d), Tolerance);
        }

        [Test]
        public void ACompleteKeyWorksEvenWhileACancelTagIsInside()
        {
            var check = new CheckSimulator(Beacon());

            check.Enter(0d, 2, SkillTags.Cold);
            check.Enter(1d, 9, SkillTags.GameMaster);
            check.Tick(10d);

            Assert.IsTrue(check.Snapshot.Latched);
            Assert.AreEqual(1f, check.Progress(10d), Tolerance);
        }

        [Test]
        public void ACompleteKeyDoesNotHoldAnUnlatchedCheckAgainstACancelTag()
        {
            CheckSpec spec = Beacon();
            spec.Latch = false;
            var check = new CheckSimulator(spec);

            check.Enter(0d, 2, SkillTags.Cold);
            check.Enter(1d, 9, SkillTags.GameMaster);

            Assert.AreEqual(1f, check.Progress(1d), Tolerance);
            Assert.AreEqual(SkillClock.Regressing, check.State(1d));
            Assert.AreEqual(0.5f, check.Progress(2d), Tolerance);
        }

        [Test]
        public void AMasterKeyActsOnlyAsItEnters()
        {
            var check = new CheckSimulator(Beacon());

            check.Enter(0d, 9, SkillTags.GameMaster);
            check.Reset(1d);
            check.Tick(5d);

            Assert.IsFalse(check.IsComplete(5d));
            Assert.AreEqual(0f, check.Progress(5d), Tolerance);
        }

        [Test]
        public void ACompleteKeyOnALatchedCheckStartsItsResetTimeAgain()
        {
            // Pinned as found: completing a check that is already latched sends it again with a
            // new stamp, and the reset time runs from that.
            CheckSpec spec = Beacon();
            spec.ResetAfter = 10f;
            var check = new CheckSimulator(spec);

            int fire = check.Enter(0d, 1, SkillTags.Fire);
            check.Tick(4d);
            check.Exit(5d, fire);
            check.Enter(9d, 9, SkillTags.GameMaster);

            check.Tick(14.5d);
            Assert.IsTrue(check.Snapshot.Latched);
            check.Tick(19d);
            Assert.IsFalse(check.Snapshot.Latched);
        }
    }
}
