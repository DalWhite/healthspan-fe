using System.Text.Json;
using System.Text.Json.Serialization;
using Healthspan.Offline;

/// <summary>
/// Offline-first enqueue path for guided-session taps (FE2, t_625ea032).
/// complete_set/undo_set ride the existing OPFS stack: ILocalStore queue →
/// SyncEngine drain → POST /sync. The server resolves the session by
/// SessionWorkoutId (GuidedSessionSetService.ResolveSessionAsync), so taps
/// made offline converge on reconnect without a second queue or a second
/// serialization scheme. Enqueue never blocks on connectivity — that is the
/// whole point of the screen.
/// </summary>
public sealed class GuidedSessionSyncService
{
    /// <summary>Sync entity name the server dispatches on (GuidedSessionSyncActions.Entity).</summary>
    public const string Entity = SyncEntities.GuidedSession;

    public const string ActionCompleteSet = SyncActions.CompleteSet;
    public const string ActionUndoSet = SyncActions.UndoSet;

    // Web defaults (camelCase, case-insensitive) — matches how the server
    // reads SyncOperation payloads (JsonSerializerDefaults.Web).
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ILocalStore _store;
    private readonly SyncStatusService _status;

    public GuidedSessionSyncService(ILocalStore store, SyncStatusService status)
    {
        _store = store;
        _status = status;
    }

    /// <summary>Queue one committed set. Offline-safe: the op sits in OPFS
    /// until SyncEngine drains it.</summary>
    public async Task EnqueueCompleteSetAsync(
        Guid sessionWorkoutId,
        int slotId,
        int reps,
        double weightKg,
        DateTimeOffset tapTs)
    {
        await EnqueueAsync(ActionCompleteSet, sessionWorkoutId, new GuidedSetSyncPayload
        {
            SessionWorkoutId = sessionWorkoutId,
            SlotId = slotId,
            Reps = reps,
            WeightKg = weightKg,
            TapTs = tapTs.ToUnixTimeMilliseconds()
        });
    }

    /// <summary>Queue the undo of the last committed set of a slot.</summary>
    public async Task EnqueueUndoSetAsync(
        Guid sessionWorkoutId,
        int slotId,
        DateTimeOffset tapTs)
    {
        await EnqueueAsync(ActionUndoSet, sessionWorkoutId, new GuidedSetSyncPayload
        {
            SessionWorkoutId = sessionWorkoutId,
            SlotId = slotId,
            TapTs = tapTs.ToUnixTimeMilliseconds()
        });
    }

    private async Task EnqueueAsync(string action, Guid sessionWorkoutId, GuidedSetSyncPayload payload)
    {
        // ClientEntityId must be UNIQUE PER TAP: the API persists one Exercise
        // row per complete_set with ClientEntityId, which carries a global
        // unique index (MainDbContext). Reusing the session id made every
        // second tap of the same session fail with a DbUpdateException
        // ("The operation could not be saved") — the E2E offline run proved
        // it. A fresh GUID keeps retries of the SAME queued op idempotent
        // (the op row persists it) while distinct taps never collide.
        await _store.EnqueueAsync(new SyncOperation
        {
            Entity = Entity,
            Action = action,
            ClientEntityId = Guid.NewGuid(),
            Payload = JsonSerializer.Serialize(payload, JsonOptions)
        });

        // Stale cached GETs must not shadow the queued tap: the session
        // snapshot is cached by OfflineHttpHandler under its path key
        // (sessions/{id}). Do NOT touch the guided-session:* resume key —
        // wiping it would break resume after reload.
        await _store.InvalidateCacheAsync($"sessions/{sessionWorkoutId}");
        _status.SetPendingCount(await _store.CountPendingAsync());
    }

    private sealed class GuidedSetSyncPayload
    {
        public Guid? SessionWorkoutId { get; set; }
        public Guid? ClientWorkoutId { get; set; }
        public int SlotId { get; set; }
        public int Reps { get; set; }
        public double WeightKg { get; set; }
        public double? BodyweightKg { get; set; }
        public string? Notes { get; set; }

        // Server contract is snake_case here (GuidedSessionCompleteSetPayload).
        [JsonPropertyName("tap_ts")]
        public long TapTs { get; set; }
    }
}