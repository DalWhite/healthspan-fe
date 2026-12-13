/// <summary>
/// Slim projection of the guided-session contract (POST /sessions/from-plan and
/// GET /sessions/{id}) for the entry states — FE1 (t_eb7cabd4), extended by
/// FE2 (t_625ea032) with the frozen snapshot: slots, per-slot progress and
/// totals. Unknown JSON properties are ignored by the resolver.
/// </summary>
public class GuidedSessionResource
{
    public Guid SessionId { get; set; }
    public Guid RoutineId { get; set; }
    public int TemplateId { get; set; }
    public string State { get; set; } = string.Empty;
    public int Version { get; set; }
    public bool CoachSigned { get; set; }
    public string? CoachName { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    /// <summary>Frozen workout slots, in order (handoff §3).</summary>
    public List<GuidedSessionSlotResource> Slots { get; set; } = [];

    /// <summary>Server-side progress per slot.</summary>
    public List<GuidedSessionProgressResource> Progress { get; set; } = [];

    /// <summary>Aggregate planned/done sets.</summary>
    public GuidedSessionTotalsResource Totals { get; set; } = new();
}

/// <summary>One slot of the frozen snapshot.</summary>
public class GuidedSessionSlotResource
{
    public int SlotId { get; set; }
    public int Order { get; set; }
    public int ExerciseTypeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ImageRoute { get; set; }
    public int Sets { get; set; }
    public int Reps { get; set; }
    public double LoadKg { get; set; }
    public int RestSeconds { get; set; }
    public string? Tip { get; set; }
    public GuidedSessionSlotMusclesResource? Muscles { get; set; }
}

/// <summary>Muscle groups of a slot exercise (FE3 silhouette).</summary>
public class GuidedSessionSlotMusclesResource
{
    public List<string> Primary { get; set; } = [];
    public List<string> Secondary { get; set; } = [];
}

/// <summary>Server-side progress for one slot.</summary>
public class GuidedSessionProgressResource
{
    public int SlotId { get; set; }
    public int SetsDone { get; set; }
    public int? RepsLast { get; set; }
    public bool Done { get; set; }
}

/// <summary>Aggregate progress for the whole session.</summary>
public class GuidedSessionTotalsResource
{
    public int SetsPlanned { get; set; }
    public int SetsDone { get; set; }
}

/// <summary>
/// Body of POST /sessions/from-plan. clientSessionId is FE-generated (UUID v4)
/// and identifies the session while it is offline; the server resolves it
/// through the /sync idMap. The endpoint is idempotent by DailySessionKey: a
/// second call the same day resumes (200) instead of creating a second Workout.
/// </summary>
public class GuidedSessionStartRequest
{
    public Guid RoutineId { get; set; }
    public int? WorkoutTemplateId { get; set; }
    public Guid ClientSessionId { get; set; }
}