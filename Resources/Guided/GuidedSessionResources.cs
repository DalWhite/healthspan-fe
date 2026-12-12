/// <summary>
/// Slim projection of the guided-session contract (POST /sessions/from-plan and
/// GET /sessions/{id}) for the entry states — FE1 (t_eb7cabd4). FE2
/// (núcleo /training/session) extends this record with slots, progress and
/// totals when it lands; unknown JSON properties are ignored by the resolver.
/// </summary>
public class GuidedSessionResource
{
    public Guid SessionId { get; set; }
    public Guid RoutineId { get; set; }
    public string State { get; set; } = string.Empty;
    public bool CoachSigned { get; set; }
    public string? CoachName { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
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