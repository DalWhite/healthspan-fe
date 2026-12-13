namespace Healthspan.Offline;

/// <summary>
/// A pending local-first write waiting to be replayed against the API.
/// OpId is client-generated and doubles as the server-side dedupe key.
/// </summary>
public sealed class SyncOperation
{
    public Guid OpId { get; init; } = Guid.NewGuid();
    public required string Entity { get; init; }
    public required string Action { get; init; }
    public Guid? ClientEntityId { get; init; }
    public required string Payload { get; init; }
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}

public static class SyncEntities
{
    public const string Workout = "workout";
    public const string Exercise = "exercise";
    public const string WorkoutBlock = "workout_block";

    /// <summary>Guided-session taps (FE2 t_625ea032). Server dispatch: GuidedSessionSyncActions.</summary>
    public const string GuidedSession = "guided_session";
}

public static class SyncActions
{
    public const string Create = "create";
    public const string Update = "update";
    public const string Delete = "delete";
    public const string Duplicate = "duplicate";

    /// <summary>Commit one guided-session set (server: GuidedSessionSyncActions.CompleteSet).</summary>
    public const string CompleteSet = "complete_set";

    /// <summary>Undo the last committed set of a slot (server: GuidedSessionSyncActions.UndoSet).</summary>
    public const string UndoSet = "undo_set";
}
