using System;
using System.Collections.Generic;

namespace NightWatch.Presentation
{
    public interface ICViewFeed
    {
        CViewFrame Read();
        void Send(CIntent intent);
        event Action<CCue> CueReceived;
    }

    public readonly struct CIntent
    {
        public CIntent(string action, string targetId)
        {
            Action = action;
            TargetId = targetId;
        }

        public string Action { get; }
        public string TargetId { get; }
    }

    public enum CViewPhase { Preparation, Defense, TechnicalGrace, Dawn, Ended }
    public enum CResource { None, Plank, Trap, Bandage, Battery }
    public enum CPlayerStatus { Active, Downed, Disconnected }
    public enum CInteractionStatus { Idle, InProgress, Rejected, Canceled }
    public enum CChannelKind { Instant, Hold }
    public enum COutcomeReason { Victory, AllConnectedDown, ZeroIntegrity, SessionInterrupted, HostDeparture }
    public enum CThreatFamily { Breaker, Crawler }
    public enum CUrgency { Warning, Immediate }
    public enum CCueKind { ThreatWarning, ElectricalDisturbance, GraceExpired }
    public enum CVerification { None, Ambient, Verified }

    public readonly struct CStackView
    {
        public CStackView(CResource resource, int count)
        {
            Resource = resource;
            Count = count;
        }

        public CResource Resource { get; }
        public int Count { get; }
    }

    public readonly struct CStockView
    {
        public CStockView(int planks, int traps, int bandages, int batteries)
        {
            Planks = planks;
            Traps = traps;
            Bandages = bandages;
            Batteries = batteries;
        }

        public int Planks { get; }
        public int Traps { get; }
        public int Bandages { get; }
        public int Batteries { get; }
    }

    public readonly struct CFlashlightView
    {
        public CFlashlightView(bool isOn, float batterySeconds)
        {
            IsOn = isOn;
            BatterySeconds = batterySeconds;
        }

        public bool IsOn { get; }
        public float BatterySeconds { get; }
    }

    public readonly struct CPlayerView
    {
        public CPlayerView(string playerId, CPlayerStatus status, string locationId, float? reconnectRemainingSeconds = null)
        {
            PlayerId = playerId;
            Status = status;
            LocationId = locationId;
            ReconnectRemainingSeconds = reconnectRemainingSeconds;
        }

        public string PlayerId { get; }
        public CPlayerStatus Status { get; }
        public string LocationId { get; }
        public float? ReconnectRemainingSeconds { get; }
    }

    public readonly struct CEntryView
    {
        public CEntryView(string locationId, string trapSocketId, int barricadeSegments)
        {
            LocationId = locationId;
            TrapSocketId = trapSocketId;
            BarricadeSegments = barricadeSegments;
        }

        public string LocationId { get; }
        public string TrapSocketId { get; }
        public int BarricadeSegments { get; }
    }

    public readonly struct CInteractionView
    {
        public CInteractionView(CIntent intent, CInteractionStatus status, float progress = 0, string reason = null)
        {
            Intent = intent;
            Status = status;
            Progress = progress;
            Reason = reason;
        }

        public CIntent Intent { get; }
        public CInteractionStatus Status { get; }
        public float Progress { get; }
        public string Reason { get; }
    }

    public readonly struct CInteractionOption
    {
        public CInteractionOption(CIntent intent, string label, CChannelKind channelKind, bool isEligible)
        {
            Intent = intent;
            Label = label;
            ChannelKind = channelKind;
            IsEligible = isEligible;
        }

        public CIntent Intent { get; }
        public string Label { get; }
        public CChannelKind ChannelKind { get; }
        public bool IsEligible { get; }
    }

    public readonly struct CWarningView
    {
        public CWarningView(string obligationId, string locationId, CThreatFamily family, CUrgency urgency, float remainingSeconds)
        {
            ObligationId = obligationId;
            LocationId = locationId;
            Family = family;
            Urgency = urgency;
            RemainingSeconds = remainingSeconds;
        }

        public string ObligationId { get; }
        public string LocationId { get; }
        public CThreatFamily Family { get; }
        public CUrgency Urgency { get; }
        public float RemainingSeconds { get; }
    }

    public readonly struct CDawnView
    {
        public CDawnView(string breachedEntryId, CThreatFamily breachCause, int integrityLost, CStockView suppliesUsed, int nextNight)
        {
            BreachedEntryId = breachedEntryId;
            BreachCause = breachCause;
            IntegrityLost = integrityLost;
            SuppliesUsed = suppliesUsed;
            NextNight = nextNight;
        }

        public string BreachedEntryId { get; }
        public CThreatFamily BreachCause { get; }
        public int IntegrityLost { get; }
        public CStockView SuppliesUsed { get; }
        public int NextNight { get; }
    }

    public readonly struct CCue
    {
        public CCue(
            string runId, long epoch, long sequence, CCueKind kind, string locationId,
            CVerification verification, CThreatFamily? family = null, CUrgency? urgency = null)
        {
            RunId = runId;
            Epoch = epoch;
            Sequence = sequence;
            Kind = kind;
            LocationId = locationId;
            Verification = verification;
            Family = family;
            Urgency = urgency;
        }

        public string RunId { get; }
        public long Epoch { get; }
        public long Sequence { get; }
        public CCueKind Kind { get; }
        public string LocationId { get; }
        public CVerification Verification { get; }
        public CThreatFamily? Family { get; }
        public CUrgency? Urgency { get; }
    }

    public sealed class CViewFrame
    {
        public CViewFrame(
            string runId, long epoch, long revision, int night, CViewPhase phase, float remainingSeconds,
            float graceRemainingSeconds, int integrity, string localPlayerId, CStackView firstStack,
            CStackView secondStack, CFlashlightView flashlight, IEnumerable<CPlayerView> roster,
            CStockView stash, IEnumerable<CEntryView> entries, CInteractionView interaction = default,
            IEnumerable<CInteractionOption> options = null, CWarningView? warning = null,
            bool isSuspended = false, CDawnView? dawn = null, COutcomeReason? outcome = null)
        {
            RunId = runId;
            Epoch = epoch;
            Revision = revision;
            Night = night;
            Phase = phase;
            RemainingSeconds = remainingSeconds;
            GraceRemainingSeconds = graceRemainingSeconds;
            Integrity = integrity;
            LocalPlayerId = localPlayerId;
            Stacks = Array.AsReadOnly(new[] { firstStack, secondStack });
            Flashlight = flashlight;
            Roster = new List<CPlayerView>(roster).AsReadOnly();
            Stash = stash;
            Entries = new List<CEntryView>(entries).AsReadOnly();
            Interaction = interaction;
            Options = new List<CInteractionOption>(options ?? Array.Empty<CInteractionOption>()).AsReadOnly();
            Warning = warning;
            IsSuspended = isSuspended;
            Dawn = dawn;
            Outcome = outcome;
        }

        public string RunId { get; }
        public long Epoch { get; }
        public long Revision { get; }
        public int Night { get; }
        public CViewPhase Phase { get; }
        public float RemainingSeconds { get; }
        public float GraceRemainingSeconds { get; }
        public int Integrity { get; }
        public string LocalPlayerId { get; }
        public IReadOnlyList<CStackView> Stacks { get; }
        public CFlashlightView Flashlight { get; }
        public IReadOnlyList<CPlayerView> Roster { get; }
        public CStockView Stash { get; }
        public IReadOnlyList<CEntryView> Entries { get; }
        public CInteractionView Interaction { get; }
        public IReadOnlyList<CInteractionOption> Options { get; }
        public CWarningView? Warning { get; }
        public bool IsSuspended { get; }
        public CDawnView? Dawn { get; }
        public COutcomeReason? Outcome { get; }
    }
}
