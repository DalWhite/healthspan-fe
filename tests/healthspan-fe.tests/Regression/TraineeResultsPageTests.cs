using System.Globalization;
using System.Net;
using System.Net.Http;
using Bunit;
using Bunit.TestDoubles;
using FluentAssertions;
using healthspan_fe.tests.Infrastructure;
using healthspan_fe_wasm_pwa.Pages.Trainees;
using healthspan_fe_wasm_pwa.Services.Results;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;
using Xunit;

namespace healthspan_fe.tests.Regression;

/// <summary>
/// TraineeResults page (spec results-kpis-ux-t_33c412cf.md, t_e1eef40f): the
/// §4 state copy rendered verbatim, zero client-side recomputation (null is
/// never 0), the reserved skeleton geometry and the error contract. Data comes
/// through ResultsFixtures — the same seam the DI uses until API PR #27 ships.
/// </summary>
public class TraineeResultsPageTests : BlazorTestBase
{
    private const string TraineeId = ResultsFixtures.TraineeId; // "t-ana"

    private static Task<T> Faulted<T>(Exception ex) => Task.FromException<T>(ex);

    private static ResultsMonthResponse Month(string month,
        ResultsConsistency consistency, ResultsWeight weight, ResultsStrength strength) =>
        new(TraineeId, "2026-10-01T06:00:00Z", month, consistency, weight, strength);

    private static ResultsSeries EmptySeries(string traineeId) =>
        new(traineeId, "2026-10-01T06:00:00Z", [], [], [], new ResultsStrengthSeries([], []));

    private IRenderedComponent<TraineeResults> RenderPage(string traineeId = TraineeId)
    {
        Services.AddSingleton<IResultsClient>(new ResultsFixtures());
        return RenderComponent<TraineeResults>(p => p.Add(x => x.TraineeId, traineeId));
    }

    /// <summary>Drives the month selector like a user (native input, onchange).</summary>
    private static void SelectMonth(IRenderedComponent<TraineeResults> cut, string month) =>
        cut.Find("input.hs-month-input").Change(month);

    private static void WaitForCards(IRenderedComponent<TraineeResults> cut) =>
        cut.WaitForState(() => cut.FindAll(".hs-results-card").Count == 3);

    // ── Skeleton / CLS ────────────────────────────────────────────────

    [Fact]
    public void Skeleton_Reserves_Final_Geometry_Until_Both_Calls_Land()
    {
        var monthTcs = new TaskCompletionSource<ResultsMonthResponse?>();
        var seriesTcs = new TaskCompletionSource<ResultsSeries>();
        Services.AddSingleton<IResultsClient>(
            new StubResultsClient(monthTcs.Task, seriesTcs.Task, Task.FromResult<string?>(null)));

        var cut = RenderComponent<TraineeResults>(p => p.Add(x => x.TraineeId, TraineeId));

        // Spec §4: 209/172/266px reserved at 390px until month AND series land.
        cut.FindAll(".hs-results-card.hs-results-skeleton")
            .Select(s => s.GetAttribute("style"))
            .Should().BeEquivalentTo(["height:209px", "height:172px", "height:266px"],
                opt => opt.WithStrictOrdering());
        cut.FindAll(".hs-results-skeleton-line").Should().HaveCount(1);

        monthTcs.SetResult(Month("2026-09",
            new ResultsConsistency(ResultsState.Ok, 0.75, -10, 9),
            new ResultsWeight(ResultsState.Ok, 81.4, -0.6),
            new ResultsStrength(ResultsState.Ok, 4.2, [])));
        seriesTcs.SetResult(new ResultsSeries(TraineeId, "2026-10-01T06:00:00Z",
            ["2026-09"],
            [new ResultsConsistency(ResultsState.Ok, 0.75, null, 9)],
            [new ResultsWeight(ResultsState.Ok, 81.4, null)],
            new ResultsStrengthSeries(
                [new ResultsStrengthPoint("2026-09", ResultsState.Ok, 4.2)], [])));

        cut.WaitForState(() => cut.FindAll(".hs-results-skeleton").Count == 0);
        cut.FindAll(".hs-results-card").Should().HaveCount(3);
    }

    // ── §4 states: exact copy, null ≠ 0 ───────────────────────────────

    [Fact]
    public void Default_Current_Month_Renders_NotStarted_States_Never_Fake_Zeros()
    {
        // The fixture answers well-formed months outside its set with explicit
        // not_started payloads (contract fidelity), so the default view is a
        // real KPI state — no fake 0s anywhere.
        var cut = RenderPage();
        WaitForCards(cut);

        cut.FindAll(".hs-results-state").Should().HaveCount(3);
        cut.Find("#card-consistency").TextContent.Should().Contain("Todavía no completó sessions");
        cut.FindAll(".hs-results-hero").Should().BeEmpty();
        cut.FindAll(".hs-results-bars i").Should().BeEmpty();
    }

    [Fact]
    public void Ok_Month_Renders_Summary_Heroes_Chips_And_Graphic_Data()
    {
        var cut = RenderPage();
        WaitForCards(cut);
        SelectMonth(cut, "2026-09");

        cut.WaitForAssertion(() =>
        {
            var summary = cut.Find(".hs-results-summary").TextContent;
            summary.Should().Contain("En septiembre:");
            summary.Should().Contain("9 sesiones");
            summary.Should().Contain($"75{ResultsFormat.Nbsp}% de constancia");
            summary.Should().Contain($"\u22120,6{ResultsFormat.Nbsp}kg");
            summary.Should().Contain($"+4,2{ResultsFormat.Nbsp}% fuerza");
        });

        // Heroes rendered AS-IS from the JSON (no client recomputation).
        var heroes = cut.FindAll(".hs-results-hero-num").Select(h => h.TextContent).ToList();
        heroes.Should().Contain(h => h.Contains($"75{ResultsFormat.Nbsp}%"));
        heroes.Should().Contain(h => h.Contains($"81,4{ResultsFormat.Nbsp}kg"));
        heroes.Should().Contain(h => h.Contains($"+4,2{ResultsFormat.Nbsp}%"));

        cut.Find(".hs-session-chip").TextContent.Should().Be("9 sessions");

        // Type chips: units never mixed; plateau prints ± 0.
        var chips = cut.FindAll(".hs-type-chip").Select(c => c.TextContent).ToList();
        chips.Should().HaveCount(5);
        chips.Should().Contain(c => c.Contains("Sentadilla") && c.Contains($"+2,5{ResultsFormat.Nbsp}kg"));
        chips.Should().Contain(c => c.Contains($"± 0{ResultsFormat.Nbsp}kg"));      // deadlift plateau
        chips.Should().Contain(c => c.Contains($"+1,8{ResultsFormat.Nbsp}reps"));
        chips.Should().Contain(c => c.Contains($"+6,0{ResultsFormat.Nbsp}%"));       // Dominada
        chips.Should().Contain(c => c.Contains($"\u22121,2{ResultsFormat.Nbsp}%"));  // Muscle-up

        // Bars + axis + sr-only data (spec §7).
        cut.FindAll(".hs-results-bars i").Should().HaveCount(6);
        cut.FindAll(".hs-results-bars-x b").Should().HaveCount(6);
        cut.FindAll("#bars-data-a li").Should().HaveCount(6);
        cut.FindAll("#bars-data-a li").Last().TextContent.Should().Contain("septiembre");
    }

    [Fact]
    public void Weight_CurrentOnly_Keeps_Hero_With_Locked_Why_And_No_Delta()
    {
        var cut = RenderPage();
        WaitForCards(cut);
        SelectMonth(cut, "2026-01");

        cut.WaitForAssertion(() =>
        {
            var card = cut.Find("#card-weight");
            card.TextContent.Should().Contain("Still no previous registration");
            cut.Find("#card-weight .hs-results-hero-num").TextContent.Should().Contain("79,5");
            cut.FindAll("#card-weight .hs-delta-chip").Should().BeEmpty();
        });
    }

    [Fact]
    public void Strength_InsufficientData_Renders_Exact_Copy()
    {
        var cut = RenderPage();
        WaitForCards(cut);
        SelectMonth(cut, "2026-06");

        cut.WaitForAssertion(() =>
        {
            var card = cut.Find("#card-strength");
            card.TextContent.Should().Contain("Insufficient data");
            card.TextContent.Should().Contain("Needs at least two sessions with registered load.");
            cut.FindAll("#card-strength .hs-type-chip").Should().BeEmpty();
        });
    }

    [Fact]
    public void Weight_InsufficientData_Renders_Exact_Copy()
    {
        var cut = RenderPage();
        WaitForCards(cut);
        SelectMonth(cut, "2026-02");

        cut.WaitForAssertion(() =>
        {
            var card = cut.Find("#card-weight");
            card.TextContent.Should().Contain("Insufficient data");
            card.TextContent.Should().Contain("Needs at least two weight registrations.");
        });
    }

    [Fact]
    public void Weight_Plateau_Renders_Flat_Chip_Never_Judgment_Colors()
    {
        var cut = RenderPage();
        WaitForCards(cut);
        SelectMonth(cut, "2026-07");

        cut.WaitForAssertion(() =>
        {
            var chip = cut.Find("#card-weight .hs-delta-chip");
            chip.GetAttribute("class").Should().Contain("chip-flat");
            chip.TextContent.Should().Contain("± 0,0");
        });
    }

    [Fact]
    public void Series_Gap_Omits_Month_And_Marks_It_Dashed_And_SrOnly()
    {
        var cut = RenderPage();
        WaitForCards(cut);
        SelectMonth(cut, "2026-09");

        cut.WaitForState(() => cut.FindAll(".hs-results-line").Count == 1);

        // August (2026-08) has no weight reading in the series: dashed connector
        // + vertical marker, never interpolated (spec §4).
        cut.FindAll(".hs-results-line line[stroke-dasharray]").Should().HaveCount(2);

        var lineData = cut.FindAll("#line-data-a li").Select(li => li.TextContent).ToList();
        lineData.Should().HaveCount(6);
        lineData.Should().Contain("Sin lectura en agosto");
    }

    // ── Header / selector ─────────────────────────────────────────────

    [Fact]
    public void Subtitle_Shows_Month_Year_And_Trainee_Name()
    {
        Services.AddSingleton<IResultsClient>(new ResultsFixtures());

        var cut = RenderComponent<TraineeResults>(p => p.Add(x => x.TraineeId, TraineeId));
        WaitForCards(cut);
        SelectMonth(cut, "2026-09");

        cut.WaitForAssertion(() =>
            cut.Find(".hs-page-subtitle").TextContent.Should().Be("septiembre 2026 · Ana López"));

        var anonymous = RenderComponent<TraineeResults>(p => p.Add(x => x.TraineeId, "t-desconocido"));
        WaitForCards(anonymous);
        anonymous.WaitForAssertion(() =>
            anonymous.Find(".hs-page-subtitle").TextContent.Should().Be("diciembre 2026"));
    }

    [Fact]
    public void Month_Selector_Defaults_To_Current_Month_With_No_Future()
    {
        var cut = RenderPage();
        var input = cut.Find("input.hs-month-input");
        input.GetAttribute("max").Should().Be(DateTime.UtcNow.ToString("yyyy-MM", CultureInfo.InvariantCulture));
        input.GetAttribute("aria-label").Should().Be("Mes");
    }

    [Fact]
    public void Month_Change_Fetches_Only_The_Month()
    {
        var client = new CountingResultsClient();
        Services.AddSingleton<IResultsClient>(client);
        var cut = RenderComponent<TraineeResults>(p => p.Add(x => x.TraineeId, TraineeId));

        cut.WaitForState(() => client.MonthCalls == 1 && client.SeriesCalls == 1);

        SelectMonth(cut, "2025-12");
        cut.WaitForState(() => client.MonthCalls == 2);

        // The series is per-trainee, never per-month (spec §2).
        client.SeriesCalls.Should().Be(1);
    }

    // ── Error contract ────────────────────────────────────────────────

    [Fact]
    public void Network_Error_Renders_Existing_Error_State_With_Reintentar()
    {
        var client = new FlakyResultsClient();
        Services.AddSingleton<IResultsClient>(client);
        var cut = RenderComponent<TraineeResults>(p => p.Add(x => x.TraineeId, TraineeId));

        cut.WaitForState(() => cut.FindAll(".hs-error-state").Count == 1);
        cut.Find(".hs-error-state button").TextContent.Should().Be("Reintentar");

        cut.Find(".hs-error-state button").Click();
        cut.WaitForState(() => client.MonthCalls == 2);
        cut.WaitForState(() => cut.FindAll(".hs-error-state").Count == 0);
        cut.FindAll(".hs-results-card").Should().HaveCount(3);
    }

    [Fact]
    public void Forbidden_Renders_App_Shell_Empty_State_Without_Retry()
    {
        Services.AddSingleton<IResultsClient>(new StubResultsClient(
            Faulted<ResultsMonthResponse?>(new ResultsApiException("forbidden", null, HttpStatusCode.Forbidden)),
            Task.FromResult(EmptySeries(TraineeId)),
            Task.FromResult<string?>(null)));

        var cut = RenderComponent<TraineeResults>(p => p.Add(x => x.TraineeId, TraineeId));

        cut.WaitForState(() => cut.FindAll(".hs-empty-state").Count == 1);
        cut.Find(".hs-empty-state").TextContent.Should().Contain("No results found");
    }

    [Fact]
    public void Month_404_Renders_App_Shell_Empty_State()
    {
        Services.AddSingleton<IResultsClient>(new StubResultsClient(
            Task.FromResult<ResultsMonthResponse?>(null), // month 404 → null per IResultsClient
            Task.FromResult(EmptySeries(TraineeId)),
            Task.FromResult<string?>(null)));

        var cut = RenderComponent<TraineeResults>(p => p.Add(x => x.TraineeId, TraineeId));

        cut.WaitForState(() => cut.FindAll(".hs-empty-state").Count == 1);
    }

    // ── 4th button on /trainees ───────────────────────────────────────

    [Fact]
    public void Trainees_Page_Fourth_Button_Navigates_To_Results_Page()
    {
        MockHttp.When("/users/trainees")
            .Respond("application/json",
                """[{"id":"7c1d0e2a-9b3f-4a5c-8d6e-1f2a3b4c5d6e","name":"Ana López"}]""");

        var navigation = (FakeNavigationManager)Services.GetRequiredService<NavigationManager>();
        var cut = RenderComponent<Trainees>();

        cut.WaitForAssertion(() => cut.FindAll("button")
            .Should().Contain(b => b.TextContent.Trim() == "Results"));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Results").Click();

        navigation.History.Should().Contain(n =>
            n.Uri.EndsWith("/trainees/7c1d0e2a-9b3f-4a5c-8d6e-1f2a3b4c5d6e/results"));
    }

    // ── Test doubles ──────────────────────────────────────────────────

    private sealed class StubResultsClient(
        Task<ResultsMonthResponse?> monthTask,
        Task<ResultsSeries> seriesTask,
        Task<string?> nameTask) : IResultsClient
    {
        public Task<ResultsMonthResponse?> GetMonthAsync(string traineeId, string month, CancellationToken ct = default) => monthTask;
        public Task<ResultsSeries> GetSeriesAsync(string traineeId, int months = 6, CancellationToken ct = default) => seriesTask;
        public Task<string?> GetTraineeNameAsync(string traineeId, CancellationToken ct = default) => nameTask;
    }

    private sealed class CountingResultsClient : IResultsClient
    {
        public int MonthCalls;
        public int SeriesCalls;

        public Task<ResultsMonthResponse?> GetMonthAsync(string traineeId, string month, CancellationToken ct = default)
        {
            MonthCalls++;
            return Task.FromResult<ResultsMonthResponse?>(Month(month,
                new ResultsConsistency(ResultsState.Ok, 0.5, null, 5),
                new ResultsWeight(ResultsState.Ok, 80.0, null),
                new ResultsStrength(ResultsState.Ok, 1.0, [])));
        }

        public Task<ResultsSeries> GetSeriesAsync(string traineeId, int months = 6, CancellationToken ct = default)
        {
            SeriesCalls++;
            return Task.FromResult(EmptySeries(traineeId));
        }

        public Task<string?> GetTraineeNameAsync(string traineeId, CancellationToken ct = default) =>
            Task.FromResult<string?>(null);
    }

    private sealed class FlakyResultsClient : IResultsClient
    {
        private int _monthCalls;

        public int MonthCalls => _monthCalls;

        public Task<ResultsMonthResponse?> GetMonthAsync(string traineeId, string month, CancellationToken ct = default)
        {
            _monthCalls++;
            if (_monthCalls == 1)
            {
                return Task.FromException<ResultsMonthResponse?>(new HttpRequestException("network down"));
            }

            return Task.FromResult<ResultsMonthResponse?>(Month(month,
                new ResultsConsistency(ResultsState.Ok, 0.5, null, 5),
                new ResultsWeight(ResultsState.Ok, 80.0, null),
                new ResultsStrength(ResultsState.Ok, 1.0, [])));
        }

        public Task<ResultsSeries> GetSeriesAsync(string traineeId, int months = 6, CancellationToken ct = default) =>
            Task.FromResult(EmptySeries(traineeId));

        public Task<string?> GetTraineeNameAsync(string traineeId, CancellationToken ct = default) =>
            Task.FromResult<string?>(null);
    }
}