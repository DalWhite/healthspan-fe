using System.Net.Http.Json;
using System.Text.Json;
using Healthspan.Offline;

/// <summary>Entry-state machine of the guided-session card (FE1, t_eb7cabd4).</summary>
public enum GuidedEntryState
{
    Hidden,
    Loading,
    Ready,
    PlanEmpty,
    Completed,
    Error
}

public enum GuidedStartKind
{
    Started,
    PlanEmpty,
    Completed,
    RoutineNotFound,
    Error
}

public sealed record GuidedStartOutcome(GuidedStartKind Kind, GuidedSessionResource? Session);

/// <summary>
/// Reads today's plan, resolves the coach badge, caches the day's session id in
/// OPFS and drives POST /sessions/from-plan for the Hoy / Rutinas entry cards.
/// There is no GET /sessions/current (decision D3): the cached id plus the
/// plan are the resume path.
/// </summary>
public sealed class GuidedEntryService
{
    private readonly HttpClient _http;
    private readonly ILocalStore _store;
    private readonly Dictionary<Guid, (bool Signed, string? Name)> _coachCache = new();

    public GuidedEntryService(HttpClient http, ILocalStore store)
    {
        _http = http;
        _store = store;
    }

    private static string CacheKey =>
        $"guided-session:{DateOnly.FromDateTime(DateTime.Today):yyyy-MM-dd}";

    /// <summary>Today's plan; null when the call fails (the card stays hidden).</summary>
    public async Task<List<RoutinePlanResource>?> GetTodayPlanAsync()
    {
        try
        {
            var date = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd");
            return await _http.GetFromJsonAsync<List<RoutinePlanResource>>(
                $"/Routines/plan?date={date}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// coachSigned + coachName for a planned routine. The badge only shows when
    /// the routine belongs to a coach (TrainerId != null), mirroring the API
    /// (SessionsController: CoachSigned = routine.TrainerId is not null).
    /// </summary>
    public async Task<(bool Signed, string? Name)> ResolveCoachAsync(Guid routineId)
    {
        if (_coachCache.TryGetValue(routineId, out var cached))
        {
            return cached;
        }

        var result = await ResolveCoachCoreAsync(routineId);
        _coachCache[routineId] = result;
        return result;
    }

    /// <summary>Trainer display name for MyRoutines; falls back when unresolvable.</summary>
    public async Task<string> ResolveTrainerNameAsync(string trainerId)
    {
        var name = await ResolveTrainerNameCoreAsync(trainerId);
        return string.IsNullOrWhiteSpace(name) ? "TU COACH" : name;
    }

    private async Task<(bool Signed, string? Name)> ResolveCoachCoreAsync(Guid routineId)
    {
        try
        {
            var routines = await _http.GetFromJsonAsync<List<RoutineResource>>("/Routines");
            var trainerId = routines?.FirstOrDefault(r => r.Id == routineId)?.TrainerId;
            if (string.IsNullOrWhiteSpace(trainerId))
            {
                return (false, null);
            }

            return (true, await ResolveTrainerNameCoreAsync(trainerId));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return (false, null);
        }
    }

    private async Task<string?> ResolveTrainerNameCoreAsync(string trainerId)
    {
        try
        {
            var user = await _http.GetFromJsonAsync<UserResource>(
                $"/Users/{Uri.EscapeDataString(trainerId)}");
            return user?.Name;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    /// <summary>The session id cached for today, or null (OPFS miss/unavailable).</summary>
    public async Task<Guid?> GetCachedSessionIdAsync()
    {
        try
        {
            var cached = await _store.GetCachedResponseAsync(CacheKey);
            if (cached is null)
            {
                return null;
            }

            return Guid.TryParse(cached.Body.Trim(), out var id) ? id : null;
        }
        catch
        {
            // OPFS unavailable: the entry simply starts fresh.
            return null;
        }
    }

    public async Task ClearCachedSessionAsync()
    {
        try
        {
            await _store.InvalidateCacheAsync(CacheKey);
        }
        catch
        {
            // Best-effort.
        }
    }

    /// <summary>Current state of the cached session; null when gone or unreachable.</summary>
    public async Task<GuidedSessionResource?> GetSessionStatusAsync(Guid sessionId)
    {
        try
        {
            using var response = await _http.GetAsync($"/Sessions/{sessionId}");
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<GuidedSessionResource>();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// POST /sessions/from-plan for today's routine. 201 created / 200 resumed
    /// both mean "session active"; 400 plan_empty, 409 session_completed and
    /// 404 routine_not_found map 1:1 onto the entry card states (D4: a 409
    /// never creates a new session).
    /// </summary>
    public async Task<GuidedStartOutcome> StartAsync(Guid routineId)
    {
        try
        {
            var request = new GuidedSessionStartRequest
            {
                RoutineId = routineId,
                ClientSessionId = Guid.NewGuid(),
            };

            using var response = await _http.PostAsJsonAsync(
                "/Sessions/from-plan", request);
            var status = (int)response.StatusCode;

            if (status is 200 or 201)
            {
                var session = await response.Content.ReadFromJsonAsync<GuidedSessionResource>();
                if (session is not null)
                {
                    try
                    {
                        await _store.CacheResponseAsync(
                            CacheKey, status, "text/plain", session.SessionId.ToString());
                    }
                    catch
                    {
                        // Caching is best-effort; the session exists server-side.
                    }
                }

                return new GuidedStartOutcome(GuidedStartKind.Started, session);
            }

            return status switch
            {
                400 => new GuidedStartOutcome(GuidedStartKind.PlanEmpty, null),
                409 => new GuidedStartOutcome(GuidedStartKind.Completed, null),
                404 => new GuidedStartOutcome(GuidedStartKind.RoutineNotFound, null),
                _ => new GuidedStartOutcome(GuidedStartKind.Error, null),
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return new GuidedStartOutcome(GuidedStartKind.Error, null);
        }
    }
}