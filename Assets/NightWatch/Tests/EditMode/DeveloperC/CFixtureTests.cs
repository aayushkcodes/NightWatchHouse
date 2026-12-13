using System.Collections.Generic;
using System.Linq;
using NightWatch.DeveloperC.Fixture;
using NightWatch.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NightWatch.Tests.DeveloperC
{
    public sealed class CFixtureTests
    {
        private const string ScenePath = CottageFixtureSceneBinding.ScenePath;
        private CottageFixtureFeed _feed;

        [SetUp]
        public void CreateFeed() => _feed = new CottageFixtureFeed();

        [Test]
        public void ReadAndSendAreIndependent()
        {
            var feed = _feed;
            feed.Load(CottageFixtureSample.Preparation);
            var before = feed.Read();
            var intent = new CIntent("Repair", "FrontDoor");

            feed.Send(intent);

            Assert.That(feed.Read(), Is.EqualTo(before));
            Assert.That(feed.Sent, Is.EqualTo(new[] { intent }));

            var secondIntent = new CIntent("PlaceTrap", "Vent");
            feed.Send(secondIntent);

            Assert.That(feed.Read(), Is.EqualTo(before));
            Assert.That(feed.Sent, Is.EqualTo(new[] { intent, secondIntent }));
        }

        [Test]
        public void PreparationHasTwoHeldStacksAndSeparateFlashlight()
        {
            var before = _feed.Read();
            Assert.That(before.Phase, Is.EqualTo(CViewPhase.Preparation));
            Assert.That(before.RemainingSeconds, Is.Positive);
            Assert.That(before.Roster.Select(p => p.Status), Is.All.EqualTo(CPlayerStatus.Active));
            Assert.That(before.Entries.Select(entry => entry.BarricadeSegments), Is.All.EqualTo(3));
            Assert.That(before.Integrity, Is.EqualTo(100));
            Assert.That(before.Stacks.Select(stack => stack.Resource), Is.EqualTo(new[] { CResource.Plank, CResource.Bandage }));
            Assert.That(before.Flashlight.BatterySeconds, Is.EqualTo(360));
            Assert.That(before.Stash.Planks, Is.Positive);

            Assert.That(((IList<CStackView>)before.Stacks).IsReadOnly, Is.True);
            Assert.That(((IList<CPlayerView>)before.Roster).IsReadOnly, Is.True);
            Assert.That(((IList<CEntryView>)before.Entries).IsReadOnly, Is.True);
        }

        [TestCase(CottageFixtureSample.VerifiedWindow, "Window", CThreatFamily.Breaker)]
        [TestCase(CottageFixtureSample.VerifiedFrontDoor, "FrontDoor", CThreatFamily.Breaker)]
        [TestCase(CottageFixtureSample.VerifiedVent, "Vent", CThreatFamily.Crawler)]
        [TestCase(CottageFixtureSample.VerifiedCellarHatch, "CellarHatch", CThreatFamily.Crawler)]
        public void VerifiedCueUsesLoadedSampleWithoutChangingFrame(
            CottageFixtureSample sample, string location, CThreatFamily family)
        {
            var cues = new List<CCue>();
            ICViewFeed feed = _feed;
            feed.CueReceived += cues.Add;

            _feed.Load(sample);
            var warning = feed.Read();

            Assert.That(cues, Is.Empty);
            Assert.That(warning.Warning.Value.RemainingSeconds, Is.Positive);
            Assert.That(_feed.PublishCue(), Is.True);
            Assert.That(feed.Read(), Is.SameAs(warning));
            Assert.That(cues.Single().RunId, Is.EqualTo(warning.RunId));
            Assert.That(cues.Single().Epoch, Is.EqualTo(warning.Epoch));
            Assert.That(cues.Single().LocationId, Is.EqualTo(location));
            Assert.That(cues.Single().Family, Is.EqualTo(family));
            Assert.That(cues.Single().Urgency, Is.EqualTo(warning.Warning.Value.Urgency));
            Assert.That(cues.Single().Verification, Is.EqualTo(CVerification.Verified));

            _feed.Load(CottageFixtureSample.AmbientLamp);
            Assert.That(feed.Read().Revision, Is.EqualTo(warning.Revision + 1));
            Assert.That(feed.Read().Warning, Is.Null);
            Assert.That(_feed.PublishCue(), Is.True);
            Assert.That(cues.Select(cue => cue.Sequence), Is.EqualTo(new[] { 1L, 2L }));
            Assert.That(cues[1].Kind, Is.EqualTo(CCueKind.ElectricalDisturbance));
            Assert.That(cues[1].Verification, Is.EqualTo(CVerification.Ambient));
            Assert.That(cues[1].Family, Is.Null);
        }

        [Test]
        public void ResetPlaybackClearsIntentsAndPreservesStreamOrdering()
        {
            var cues = new List<CCue>();
            _feed.CueReceived += cues.Add;
            _feed.Load(CottageFixtureSample.VerifiedWindow);
            var before = _feed.Read();
            Assert.That(_feed.PublishCue(), Is.True);
            _feed.Send(new CIntent("Repair", "FrontDoor"));

            _feed.ResetPlayback(CottageFixtureSample.VerifiedVent);
            var after = _feed.Read();
            Assert.That(_feed.PublishCue(), Is.True);

            Assert.That(_feed.Sent, Is.Empty);
            Assert.That(after.Warning.Value.LocationId, Is.EqualTo("Vent"));
            Assert.That(after.RunId, Is.EqualTo(before.RunId));
            Assert.That(after.Epoch, Is.EqualTo(before.Epoch));
            Assert.That(after.Revision, Is.GreaterThan(before.Revision));
            Assert.That(cues[1].Sequence, Is.GreaterThan(cues[0].Sequence));
        }

        [Test]
        public void ExplicitRejectionAndCancellationPreserveCarriedItemsAndBarricades()
        {
            _feed.Load(CottageFixtureSample.RepairInProgress);
            var before = _feed.Read();
            _feed.Send(before.Interaction.Intent);

            _feed.Load(CottageFixtureSample.RejectedRepair);
            var rejected = _feed.Read();
            Assert.That(rejected.Interaction.Status, Is.EqualTo(CInteractionStatus.Rejected));
            Assert.That(rejected.Interaction.Progress, Is.Zero);
            Assert.That(rejected.Stacks, Is.EqualTo(before.Stacks));
            Assert.That(rejected.Entries, Is.EqualTo(before.Entries));

            _feed.Load(CottageFixtureSample.CanceledRepair);
            var canceled = _feed.Read();
            Assert.That(canceled.Interaction.Status, Is.EqualTo(CInteractionStatus.Canceled));
            Assert.That(canceled.Interaction.Progress, Is.Zero);
            Assert.That(canceled.Stacks, Is.EqualTo(before.Stacks));
            Assert.That(canceled.Entries, Is.EqualTo(before.Entries));
            Assert.That(_feed.Sent, Is.EqualTo(new[] { before.Interaction.Intent }));
        }

        [Test]
        public void RelocationPreservesDownedStateAndCarriedItems()
        {
            _feed.Load(CottageFixtureSample.Downed);
            var downed = _feed.Read();
            _feed.Load(CottageFixtureSample.DownedAtRecovery);
            var relocated = _feed.Read();
            var player = relocated.Roster.Single(member => member.PlayerId == downed.LocalPlayerId);
            Assert.That(player.Status, Is.EqualTo(CPlayerStatus.Downed));
            Assert.That(player.LocationId, Is.EqualTo("SafeRecovery"));
            Assert.That(relocated.Stacks, Is.EqualTo(downed.Stacks));
            Assert.That(relocated.Options.Single().Intent.Action, Is.EqualTo("Ping"));

            _feed.Load(CottageFixtureSample.ReviveAtRecovery);
            var revive = _feed.Read().Options.Single();
            Assert.That(revive.Intent, Is.EqualTo(new CIntent("Revive", player.PlayerId)));
            Assert.That(revive.IsEligible, Is.True);
        }

        [Test]
        public void GracePausesDefenseAndKeepsTheObligationOnResume()
        {
            _feed.Load(CottageFixtureSample.VerifiedWindow);
            var defense = _feed.Read();
            _feed.Load(CottageFixtureSample.GraceTwoPlayers);
            var suspended = _feed.Read();
            Assert.That(suspended.Phase, Is.EqualTo(CViewPhase.TechnicalGrace));
            Assert.That(suspended.IsSuspended, Is.True);
            Assert.That(suspended.RemainingSeconds, Is.EqualTo(defense.RemainingSeconds));
            Assert.That(suspended.Roster.Single(p => p.Status == CPlayerStatus.Disconnected).ReconnectRemainingSeconds, Is.Positive);

            _feed.Load(CottageFixtureSample.DefenseThreePlayers);
            var threePlayerDefense = _feed.Read();
            _feed.Load(CottageFixtureSample.GraceThreePlayers);
            var grace = _feed.Read();
            Assert.That(grace.RemainingSeconds, Is.EqualTo(threePlayerDefense.RemainingSeconds));
            Assert.That(grace.Roster.Count(p => p.Status == CPlayerStatus.Active), Is.EqualTo(2));

            var cues = new List<CCue>();
            _feed.CueReceived += cues.Add;
            _feed.Load(CottageFixtureSample.GraceExpiredThreePlayers);
            var resumed = _feed.Read();
            Assert.That(resumed.Phase, Is.EqualTo(CViewPhase.Defense));
            Assert.That(resumed.GraceRemainingSeconds, Is.Zero);
            Assert.That(resumed.Warning.Value.ObligationId, Is.EqualTo(grace.Warning.Value.ObligationId));
            Assert.That(_feed.PublishCue(), Is.True);
            Assert.That(cues.Single().Kind, Is.EqualTo(CCueKind.GraceExpired));
        }

        [Test]
        public void DawnRestoresDefenseAndReplacesStock()
        {
            _feed.Load(CottageFixtureSample.Dawn);
            var dawn = _feed.Read();
            Assert.That(dawn.Phase, Is.EqualTo(CViewPhase.Dawn));
            Assert.That(dawn.Dawn.Value.BreachedEntryId, Is.EqualTo("FrontDoor"));
            Assert.That(dawn.Dawn.Value.SuppliesUsed.Planks, Is.EqualTo(1));
            Assert.That(dawn.Dawn.Value.NextNight, Is.EqualTo(2));
            Assert.That(dawn.Integrity, Is.EqualTo(100));
            Assert.That(dawn.Entries.Select(entry => entry.BarricadeSegments), Is.All.EqualTo(3));
            Assert.That(dawn.Roster.Select(player => player.Status), Is.All.EqualTo(CPlayerStatus.Active));
            Assert.That(dawn.Stacks.Select(stack => stack.Count), Is.All.EqualTo(0));
            Assert.That(dawn.Stash, Is.EqualTo(new CStockView(7, 2, 3, 2)));
        }

        [TestCase(CottageFixtureSample.Victory, COutcomeReason.Victory)]
        [TestCase(CottageFixtureSample.AllConnectedDown, COutcomeReason.AllConnectedDown)]
        [TestCase(CottageFixtureSample.ZeroIntegrity, COutcomeReason.ZeroIntegrity)]
        [TestCase(CottageFixtureSample.SessionInterrupted, COutcomeReason.SessionInterrupted)]
        [TestCase(CottageFixtureSample.HostDeparture, COutcomeReason.HostDeparture)]
        public void EndedSampleProvidesItsOutcome(CottageFixtureSample sample, COutcomeReason outcome)
        {
            _feed.Load(sample);
            Assert.That(_feed.Read().Phase, Is.EqualTo(CViewPhase.Ended));
            Assert.That(_feed.Read().Outcome, Is.EqualTo(outcome));
        }

        [Test]
        public void FixtureSceneBindsTheSampleFeedAndObservationMarkers()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), Is.Not.Null);
            var scene = SceneManager.GetSceneByPath(ScenePath);
            var openedHere = !scene.isLoaded;
            if (openedHere)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

            try
            {
                var roots = scene.GetRootGameObjects();
                var feed = CottageFixtureSceneBinding.Bind(scene);
                Assert.That(feed.Read().Phase, Is.EqualTo(CViewPhase.Preparation));
                var view = roots.Single(root => root.name == "Fixture View");
                Assert.That(view.GetComponentsInChildren<Camera>(), Has.Length.EqualTo(1));

                var markers = view.GetComponentsInChildren<Transform>(true).ToLookup(marker => marker.name,
                    marker => marker.gameObject, System.StringComparer.Ordinal);
                var markerNames = markers.Select(group => group.Key).ToArray();
                Assert.That(markerNames, Does.Contain("CrawlerCupboard"));
                Assert.That(markerNames, Does.Contain("BasementStash"));
                Assert.That(markerNames, Does.Contain("SafeRecovery"));
                var entries = feed.Read().Entries;
                Assert.That(entries.Select(entry => entry.TrapSocketId).Distinct().Count(), Is.EqualTo(4));
                foreach (var entry in entries)
                {
                    Assert.That(markerNames, Does.Contain(entry.LocationId));
                    Assert.That(markerNames, Does.Contain(entry.TrapSocketId));
                }

                var ventTrail = markers["VentTrail"].Single();
                var hatchTrail = markers["CellarHatchTrail"].Single();

                if (openedHere)
                {
                    feed.Load(CottageFixtureSample.VerifiedVent);
                    Assert.That(ventTrail.activeInHierarchy, Is.True);
                    Assert.That(hatchTrail.activeInHierarchy, Is.False);
                    feed.Load(CottageFixtureSample.VerifiedCellarHatch);
                    Assert.That(ventTrail.activeInHierarchy, Is.False);
                    Assert.That(hatchTrail.activeInHierarchy, Is.True);
                }
            }
            finally
            {
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void FixtureSceneAndAssemblyAreExcludedFromPlayer()
        {
            Assert.That(EditorBuildSettings.scenes.Select(scene => scene.path), Does.Not.Contain(ScenePath));
            var playerAssemblies = CompilationPipeline.GetAssemblies(AssembliesType.Player);
            Assert.That(playerAssemblies.Select(assembly => assembly.name),
                Does.Not.Contain(typeof(CottageFixtureFeed).Assembly.GetName().Name));
        }
    }
}
