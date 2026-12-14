using System;
using System.Collections.Generic;
using System.Linq;
using NightWatch.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NightWatch.DeveloperC.Fixture
{
    public enum CottageFixtureSample
    {
        Preparation,
        VerifiedWindow,
        VerifiedFrontDoor,
        VerifiedVent,
        VerifiedCellarHatch,
        AmbientLamp,
        RejectedRepair,
        RepairInProgress,
        CanceledRepair,
        Downed,
        DownedAtRecovery,
        ReviveAtRecovery,
        GraceTwoPlayers,
        DefenseThreePlayers,
        GraceThreePlayers,
        GraceExpiredThreePlayers,
        Dawn,
        Victory,
        AllConnectedDown,
        ZeroIntegrity,
        SessionInterrupted,
        HostDeparture
    }

    public sealed class CottageFixtureFeed : ICViewFeed
    {
        private readonly List<CIntent> _sent = new();
        private readonly Action<CottageFixtureSample> _sampleLoaded;
        private IReadOnlyList<CIntent> _sentView;
        private CViewFrame _frame;
        private CottageFixtureSample _loadedSample;
        private long _cueSequence;

        public CottageFixtureFeed() { }

        internal CottageFixtureFeed(Action<CottageFixtureSample> sampleLoaded)
        {
            _sampleLoaded = sampleLoaded;
        }

        public event Action<CCue> CueReceived;
        public IReadOnlyList<CIntent> Sent => _sentView ??= _sent.AsReadOnly();

        public CViewFrame Read()
        {
            if (_frame == null)
                Load(CottageFixtureSample.Preparation);

            return _frame;
        }

        public void Send(CIntent intent) => _sent.Add(intent);

        public void Load(CottageFixtureSample sample)
        {
            _frame = CottageFixtureSamples.Create(sample, (_frame?.Revision ?? 0) + 1);
            _loadedSample = sample;
            _sampleLoaded?.Invoke(sample);
        }

        public void ResetPlayback(CottageFixtureSample sample = CottageFixtureSample.Preparation)
        {
            _sent.Clear();
            Load(sample);
        }

        public bool PublishCue()
        {
            var frame = Read();
            if (!CottageFixtureSamples.TryCreateCue(_loadedSample, frame, _cueSequence + 1, out var cue))
                return false;

            _cueSequence = cue.Sequence;
            CueReceived?.Invoke(cue);
            return true;
        }

    }

    public static class CottageFixtureSceneBinding
    {
        public const string ScenePath = "Assets/NightWatch/World/TestScenes/CottageFixture.unity";

        public static CottageFixtureFeed Bind(Scene scene)
        {
            if (!scene.isLoaded || scene.path != ScenePath)
                throw new InvalidOperationException("Open the cottage fixture scene before binding its markers.");

            var view = scene.GetRootGameObjects().Single(root => root.name == "Fixture View");
            var anchors = GetChild(view.transform, "Anchors");
            var ventTrail = GetChild(anchors, "VentTrail").gameObject;
            var hatchTrail = GetChild(anchors, "CellarHatchTrail").gameObject;
            return new CottageFixtureFeed(sample =>
            {
                if (ventTrail != null)
                    ventTrail.SetActive(sample == CottageFixtureSample.VerifiedVent);
                if (hatchTrail != null)
                    hatchTrail.SetActive(sample == CottageFixtureSample.VerifiedCellarHatch);
            });
        }

        private static Transform GetChild(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name)
                    return child;
            }

            throw new InvalidOperationException($"The cottage fixture scene is missing {name}.");
        }
    }

    internal sealed class CottageFixtureWindow : EditorWindow
    {
        [SerializeField] private CottageFixtureSample _selectedSample;
        private Scene _boundScene;
        private CottageFixtureFeed _feed;
        private string _error;
        private CCue? _lastCue;

        [MenuItem("Night Watch/Cottage Fixture")]
        private static void Open() => GetWindow<CottageFixtureWindow>("Cottage Fixture");

        private void OnGUI()
        {
            var scene = SceneManager.GetSceneByPath(CottageFixtureSceneBinding.ScenePath);
            if (!scene.isLoaded)
            {
                _feed = null;
                if (GUILayout.Button("Open fixture scene"))
                    EditorSceneManager.OpenScene(CottageFixtureSceneBinding.ScenePath, OpenSceneMode.Additive);
                return;
            }

            if (_feed == null || _boundScene != scene)
            {
                try
                {
                    _feed = CottageFixtureSceneBinding.Bind(scene);
                    _boundScene = scene;
                    _feed.CueReceived += cue => _lastCue = cue;
                    _lastCue = null;
                    _error = null;
                }
                catch (InvalidOperationException error)
                {
                    _error = error.Message;
                    _feed = null;
                }
            }

            if (_feed == null)
            {
                EditorGUILayout.HelpBox(_error, MessageType.Error);
                return;
            }

            _selectedSample = (CottageFixtureSample)EditorGUILayout.EnumPopup("Sample", _selectedSample);
            if (GUILayout.Button("Load sample"))
                _feed.Load(_selectedSample);
            if (GUILayout.Button("Publish loaded cue"))
                _feed.PublishCue();
            if (GUILayout.Button("Reset playback"))
            {
                _feed.ResetPlayback(_selectedSample);
                _lastCue = null;
            }

            var frame = _feed.Read();
            EditorGUILayout.LabelField("Loaded frame", $"Night {frame.Night} · {frame.Phase} · revision {frame.Revision}");
            if (_lastCue is CCue lastCue)
                EditorGUILayout.LabelField("Last cue", $"{lastCue.Kind} {lastCue.LocationId}");
        }
    }

    internal static class CottageFixtureSamples
    {
        private const string RunId = "cottage-fixture";
        private const long Epoch = 1;
        private const float DefenseSeconds = 230;
        private const string PlayerOne = "Player1";
        private const string PlayerTwo = "Player2";
        private const string PlayerThree = "Player3";
        private const string Window = "Window";
        private const string FrontDoor = "FrontDoor";
        private const string Vent = "Vent";
        private const string CellarHatch = "CellarHatch";
        private const string BasementStash = "BasementStash";
        private const string SafeRecovery = "SafeRecovery";
        private const string FlickeringLamp = "FlickeringLamp";

        private static readonly CStockView NightOneStash = new(6, 2, 2, 2);
        private static readonly CIntent RepairFrontDoor = new("Repair", FrontDoor);
        private static readonly CWarningView WindowWarning =
            new("warning-1", Window, CThreatFamily.Breaker, CUrgency.Warning, 75);

        public static CViewFrame Create(CottageFixtureSample sample, long revision)
        {
            switch (sample)
            {
                case CottageFixtureSample.Preparation:
                    return Frame(revision, phase: CViewPhase.Preparation, seconds: 90, batterySeconds: 360);
                case CottageFixtureSample.VerifiedWindow:
                    return Frame(revision, warning: WindowWarning);
                case CottageFixtureSample.VerifiedFrontDoor:
                    return Frame(revision, warning: new CWarningView(
                        "warning-2", FrontDoor, CThreatFamily.Breaker, CUrgency.Warning, 75));
                case CottageFixtureSample.VerifiedVent:
                    return Frame(revision, night: 2, warning: new CWarningView(
                        "warning-3", Vent, CThreatFamily.Crawler, CUrgency.Immediate, 23));
                case CottageFixtureSample.VerifiedCellarHatch:
                    return Frame(revision, night: 2, warning: new CWarningView(
                        "warning-4", CellarHatch, CThreatFamily.Crawler, CUrgency.Immediate, 23));
                case CottageFixtureSample.AmbientLamp:
                    return Frame(revision);
                case CottageFixtureSample.RejectedRepair:
                    return Frame(revision, doorSegments: 2, interaction: new CInteractionView(
                        RepairFrontDoor, CInteractionStatus.Rejected, reason: "Repair rejected: out of reach"));
                case CottageFixtureSample.RepairInProgress:
                    return Frame(revision, doorSegments: 2, interaction: new CInteractionView(
                        RepairFrontDoor, CInteractionStatus.InProgress, progress: 0.5f));
                case CottageFixtureSample.CanceledRepair:
                    return Frame(revision, doorSegments: 2, interaction: new CInteractionView(
                        RepairFrontDoor, CInteractionStatus.Canceled, reason: "Repair canceled: moved"));
                case CottageFixtureSample.Downed:
                    return DownedFrame(revision, FrontDoor, localIsDowned: true);
                case CottageFixtureSample.DownedAtRecovery:
                    return DownedFrame(revision, SafeRecovery, localIsDowned: true);
                case CottageFixtureSample.ReviveAtRecovery:
                    return DownedFrame(revision, SafeRecovery, localIsDowned: false);
                case CottageFixtureSample.GraceTwoPlayers:
                    return GraceFrame(revision, threePlayers: false, expired: false);
                case CottageFixtureSample.DefenseThreePlayers:
                    return Frame(revision, roster: Roster(CPlayerStatus.Active, FrontDoor, threePlayers: true),
                        warning: WindowWarning);
                case CottageFixtureSample.GraceThreePlayers:
                    return GraceFrame(revision, threePlayers: true, expired: false);
                case CottageFixtureSample.GraceExpiredThreePlayers:
                    return GraceFrame(revision, threePlayers: true, expired: true);
                case CottageFixtureSample.Dawn:
                    return Frame(revision, phase: CViewPhase.Dawn, seconds: 20, batterySeconds: 360,
                        stash: new CStockView(7, 2, 3, 2), emptyHeldStacks: true, dawn: new CDawnView(
                            FrontDoor, CThreatFamily.Breaker, 10, new CStockView(1, 1, 1, 0), nextNight: 2));
                case CottageFixtureSample.Victory:
                    return EndedFrame(revision, COutcomeReason.Victory, night: 3);
                case CottageFixtureSample.AllConnectedDown:
                    return EndedFrame(revision, COutcomeReason.AllConnectedDown, roster: new[]
                    {
                        new CPlayerView(PlayerOne, CPlayerStatus.Downed, Window),
                        new CPlayerView(PlayerTwo, CPlayerStatus.Downed, FrontDoor)
                    });
                case CottageFixtureSample.ZeroIntegrity:
                    return EndedFrame(revision, COutcomeReason.ZeroIntegrity, integrity: 0);
                case CottageFixtureSample.SessionInterrupted:
                    return EndedFrame(revision, COutcomeReason.SessionInterrupted,
                        roster: Roster(CPlayerStatus.Disconnected, FrontDoor, reconnectSeconds: 0));
                case CottageFixtureSample.HostDeparture:
                    return EndedFrame(revision, COutcomeReason.HostDeparture, localPlayerId: PlayerTwo, roster: new[]
                    {
                        new CPlayerView(PlayerOne, CPlayerStatus.Disconnected, Window),
                        new CPlayerView(PlayerTwo, CPlayerStatus.Active, FrontDoor)
                    });
                default:
                    throw new ArgumentOutOfRangeException(nameof(sample), sample, null);
            }
        }

        public static bool TryCreateCue(CottageFixtureSample sample, CViewFrame frame, long sequence, out CCue cue)
        {
            switch (sample)
            {
                case CottageFixtureSample.AmbientLamp:
                    cue = new CCue(frame.RunId, frame.Epoch, sequence, CCueKind.ElectricalDisturbance,
                        FlickeringLamp, CVerification.Ambient);
                    return true;
                case CottageFixtureSample.GraceExpiredThreePlayers:
                    cue = new CCue(frame.RunId, frame.Epoch, sequence, CCueKind.GraceExpired, null, CVerification.None);
                    return true;
                case CottageFixtureSample.VerifiedWindow:
                case CottageFixtureSample.VerifiedFrontDoor:
                case CottageFixtureSample.VerifiedVent:
                case CottageFixtureSample.VerifiedCellarHatch:
                    var warning = frame.Warning.Value;
                    cue = new CCue(frame.RunId, frame.Epoch, sequence, CCueKind.ThreatWarning, warning.LocationId,
                        CVerification.Verified, warning.Family, warning.Urgency);
                    return true;
                default:
                    cue = default;
                    return false;
            }
        }

        private static CViewFrame DownedFrame(long revision, string locationId, bool localIsDowned)
        {
            var option = localIsDowned
                ? new CInteractionOption(new CIntent("Ping", locationId), "Ping for help", CChannelKind.Instant, true)
                : new CInteractionOption(new CIntent("Revive", PlayerTwo), "Revive teammate", CChannelKind.Hold, true);

            return Frame(revision, localPlayerId: localIsDowned ? PlayerTwo : PlayerOne,
                roster: Roster(CPlayerStatus.Downed, locationId), options: new[] { option });
        }

        private static CViewFrame GraceFrame(long revision, bool threePlayers, bool expired)
        {
            return Frame(revision, phase: expired ? CViewPhase.Defense : CViewPhase.TechnicalGrace,
                seconds: expired ? DefenseSeconds - 1 : DefenseSeconds, graceSeconds: expired ? 0 : 36,
                roster: Roster(CPlayerStatus.Disconnected, FrontDoor, threePlayers, reconnectSeconds: expired ? 20 : 52),
                warning: WindowWarning, suspended: !threePlayers);
        }

        private static CViewFrame EndedFrame(
            long revision, COutcomeReason outcome, int night = 1, int integrity = 100,
            string localPlayerId = PlayerOne, CPlayerView[] roster = null)
        {
            return Frame(revision, night: night, phase: CViewPhase.Ended, seconds: 0, integrity: integrity,
                localPlayerId: localPlayerId, roster: roster, outcome: outcome);
        }

        private static CPlayerView[] Roster(
            CPlayerStatus secondStatus, string secondLocation, bool threePlayers = false, float? reconnectSeconds = null)
        {
            var first = new CPlayerView(PlayerOne, CPlayerStatus.Active, Window);
            var second = new CPlayerView(PlayerTwo, secondStatus, secondLocation, reconnectSeconds);
            return threePlayers
                ? new[] { first, second, new CPlayerView(PlayerThree, CPlayerStatus.Active, BasementStash) }
                : new[] { first, second };
        }

        private static CViewFrame Frame(
            long revision, int night = 1, CViewPhase phase = CViewPhase.Defense, float seconds = DefenseSeconds,
            float graceSeconds = 0, int integrity = 100, string localPlayerId = PlayerOne, float batterySeconds = 215,
            CPlayerView[] roster = null, CStockView? stash = null, int doorSegments = 3, bool emptyHeldStacks = false,
            CInteractionView interaction = default, CInteractionOption[] options = null, CWarningView? warning = null,
            bool suspended = false, CDawnView? dawn = null, COutcomeReason? outcome = null)
        {
            return new CViewFrame(RunId, Epoch, revision, night, phase, seconds, graceSeconds, integrity, localPlayerId,
                emptyHeldStacks ? default : new CStackView(CResource.Plank, 2),
                emptyHeldStacks ? default : new CStackView(CResource.Bandage, 1),
                new CFlashlightView(false, batterySeconds),
                roster ?? Roster(CPlayerStatus.Active, FrontDoor), stash ?? NightOneStash, new[]
                {
                    new CEntryView(Window, "WindowTrapSocket", 3),
                    new CEntryView(FrontDoor, "FrontDoorTrapSocket", doorSegments),
                    new CEntryView(Vent, "VentTrapSocket", 3),
                    new CEntryView(CellarHatch, "CellarHatchTrapSocket", 3)
                }, interaction, options, warning, suspended, dawn, outcome);
        }
    }
}
