using Bunit;
using FluentAssertions;
using healthspan_fe.tests.Infrastructure;
using healthspan_fe_wasm_pwa.Pages.Training;
using healthspan_fe_wasm_pwa.Services;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace healthspan_fe.tests.Regression;

/// <summary>
/// FE2 (t_625ea032) — /training/session core: the §2 state machine, the
/// offline-first queue (taps never block and never touch the server until
/// commit), the rest ring and the in-context summary. Runs against the real
/// offline stack (InMemoryLocalStore + SyncEngine + SyncStatusService) that
/// <see cref="BlazorTestBase"/> provides — no service substitution anywhere.
/// </summary>
public class GuidedSessionCoreTests : BlazorTestBase
{
    private static readonly Guid SessionId = Guid.NewGuid();

    // ---------- fixtures ----------

    private static string SessionJson(string state = "active", int sets = 3,
        int reps = 8, int restSeconds = 90, int setsDone = 0)
    {
        var loadKg = (60d).ToString(CultureInfo.InvariantCulture);
        var done = (setsDone >= sets).ToString().ToLowerInvariant();
        return $$"""
            {
              "sessionId": "{{SessionId}}",
              "routineId": "11111111-1111-1111-1111-111111111111",
              "templateId": 1,
              "state": "{{state}}",
              "version": 1,
              "coachSigned": true,
              "coachName": "TU COACH",
              "startedAt": "2026-12-12T09:00:00Z",
              "completedAt": null,
              "slots": [
                {
                  "slotId": 1, "order": 1, "exerciseTypeId": 5,
                  "name": "Sentadilla", "imageRoute": null,
                  "sets": {{sets}}, "reps": {{reps}}, "loadKg": {{loadKg}},
                  "restSeconds": {{restSeconds}}, "tip": null, "muscles": null
                }
              ],
              "progress": [
                { "slotId": 1, "setsDone": {{setsDone}}, "repsLast": null, "done": {{done}} }
              ],
              "totals": { "setsPlanned": {{sets}}, "setsDone": {{setsDone}} }
            }
            """;
    }

    private void MockSession(string state = "active", int sets = 3, int reps = 8,
        int restSeconds = 90, int setsDone = 0) =>
        MockHttp.When(HttpMethod.Get, $"*/Sessions/{SessionId}")
            .Respond("application/json", SessionJson(state, sets, reps, restSeconds, setsDone));

    /// <summary>FE1 caches today's session id in OPFS; the page resumes from there (decision D3).</summary>
    private async Task SeedResumeAsync()
    {
        var key = $"guided-session:{DateOnly.FromDateTime(DateTime.Today):yyyy-MM-dd}";
        await OfflineStore.CacheResponseAsync(key, 200, "application/json", SessionId.ToString());
    }

    private static string Norm(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    private static string SrOnly(IRenderedComponent<Session> cut, string contains) =>
        Norm(cut.FindAll("p.hs-visually-hidden[aria-live='polite']")
            .First(p => p.TextContent.Contains(contains)).TextContent);

    private async Task<int> WaitForPendingAsync(int expected)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromSeconds(5))
        {
            var count = await OfflineStore.CountPendingAsync();
            if (count == expected)
            {
                return count;
            }
            await Task.Delay(25);
        }
        return await OfflineStore.CountPendingAsync();
    }

    // ---------- §2 states ----------

    [Fact]
    public void EmptyPlan_RendersLiteralEmptyState()
    {
        // The base suite answers GET /Routines/plan with [] — no session today.
        var cut = Render<Session>();

        cut.WaitForState(() => cut.FindAll("p.gs-state-copy").Count > 0);
        Norm(cut.Find("p.gs-state-copy").TextContent)
            .Should().Be("Aún no hay entreno de hoy");
        cut.Find("button.gs-cta-back").TextContent.Should().Contain("Ver mis rutinas");
    }

    [Fact]
    public void ServerError_WithNoCachedSession_RendersRetryAndBack()
    {
        // MockHttp answers with the FIRST matching backend definition, so the
        // base suite's default plan [] would win. Clear definitions and keep
        // only the failing plan lookup (the page calls nothing else here).
        MockHttp.ResetBackendDefinitions();
        MockHttp.When(HttpMethod.Get, "*/Routines/plan*")
            .Respond(HttpStatusCode.ServiceUnavailable);

        var cut = Render<Session>();

        cut.WaitForState(() => cut.FindAll("div.gs-state-error").Count > 0);
        Norm(cut.Find("div.gs-state-error p.gs-state-copy").TextContent)
            .Should().Be("Sin conexión y sin sesión guardada. Conéctate para empezar.");
        cut.Find("button.gs-cta-retry").TextContent.Should().Contain("Reintentar");
        cut.Find("button.gs-cta-back").TextContent.Should().Contain("Volver a Hoy");
    }

    [Fact]
    public void Resume_CachedSession_RendersActiveSlotWithoutIdInUrl()
    {
        MockSession();

        var cut = SeedResumeThenRender();

        cut.WaitForState(() => cut.FindAll(".gs-counter-hero").Count > 0);
        Norm(cut.Find(".gs-counter-hero").TextContent).Should().Be("0/8");
        SrOnly(cut, "reps de").Should().Be("Serie 1 de 3 · 0 reps de 8");
    }

    private IRenderedComponent<Session> SeedResumeThenRender()
    {
        SeedResumeAsync().GetAwaiter().GetResult();
        return Render<Session>();
    }

    // ---------- counter + rest ring ----------

    [Fact]
    public async Task Taps_AreLocalUntilCommit_ThenRestRingAndNextSet()
    {
        MockSession(sets: 2);
        var cut = SeedResumeThenRender();
        cut.WaitForState(() => cut.FindAll(".gs-counter-hero").Count > 0);

        var plus = cut.Find(".gs-plus-zone");
        plus.Click();
        plus.Click();
        Norm(cut.Find(".gs-counter-hero").TextContent).Should().Be("2/8");
        // Queue untouched: no tap reached the server or the OPFS queue yet.
        OfflineStore.CountPendingAsync().GetAwaiter().GetResult().Should().Be(0);

        cut.Find("button.gs-cta-done").Click(); // ✓ SERIE HECHA → complete_set enqueued
        cut.WaitForState(() => cut.FindAll("[role='timer']").Count > 0);
        cut.Find("[role='timer']").GetAttribute("aria-live").Should().Be("off");

        await WaitForPendingAsync(1);
        (await OfflineStore.CountPendingAsync()).Should().Be(1);
        cut.FindAll(".gs-dot-done").Should().HaveCount(1);

        // Saltar → next set, counter back to zero.
        var skip = cut.FindAll(".gs-rest-btn").First(b => b.TextContent.Contains("Saltar"));
        skip.Click();
        cut.WaitForState(() => cut.FindAll(".gs-counter-hero").Count > 0);
        SrOnly(cut, "reps de").Should().Be("Serie 2 de 2 · 0 reps de 8");
    }

    [Fact]
    public async Task Undo_AfterConfirmation_EnqueuesUndoSetAndResetsCounter()
    {
        MockSession(sets: 2);
        var cut = SeedResumeThenRender();
        cut.WaitForState(() => cut.FindAll(".gs-counter-hero").Count > 0);

        var plus = cut.Find(".gs-plus-zone");
        plus.Click();
        plus.Click();

        cut.Find("button.gs-undo").Click(); // «Deshacer serie» — reps>0 ⇒ asks first
        cut.WaitForState(() => cut.FindAll("[role='alertdialog']").Count > 0);
        cut.Find("[role='alertdialog']").TextContent.Should().Contain("¿Deshacer la última serie?");

        cut.Find("button.gs-undo-yes").Click(); // «Sí, deshacer»
        cut.WaitForState(() => !cut.Markup.Contains("gs-undo-confirm"), TimeSpan.FromSeconds(5));
        await WaitForPendingAsync(1);
        (await OfflineStore.CountPendingAsync()).Should().Be(1);
        // Counter back to zero for the (un)done set.
        cut.WaitForState(() => cut.FindAll(".gs-counter-hero").Count == 1
            && Norm(cut.Find(".gs-counter-hero").TextContent) == "0/8",
            TimeSpan.FromSeconds(5));
    }

    // ---------- offline-first ----------

    [Fact]
    public async Task Offline_BannerUp_TapsStillQueueAndChipShowsPending()
    {
        OfflineStatus.MarkOffline();
        MockSession(sets: 2);
        var cut = SeedResumeThenRender();

        cut.WaitForState(() => cut.FindAll(".gs-offline-banner").Count > 0);
        Norm(cut.Find(".gs-offline-banner").TextContent)
            .Should().Be("SIN CONEXIÓN — tus toques se guardan");

        cut.WaitForState(() => cut.FindAll(".gs-plus-zone").Count > 0);
        cut.Find(".gs-plus-zone").Click();
        cut.Find("button.gs-cta-done").Click();
        await WaitForPendingAsync(1);

        cut.WaitForState(() => cut.Markup.Contains("PENDIENTE"), TimeSpan.FromSeconds(5));
        cut.Markup.Should().Contain("PENDIENTE");
        // The workout never blocks: the machine advanced to the rest ring
        // offline, exactly as it would online.
        cut.WaitForState(() => cut.FindAll("[role='timer']").Count > 0);
    }

    [Fact]
    public async Task GoingOfflineMidSet_DoesNotResetCounterOrDisableCommit()
    {
        // E2E regression (t_625ea032): taps online, then going offline
        // re-renders the page (banner + chip). Identical parameters must NOT
        // zero the counter — OnParametersSet used to reset unconditionally,
        // disabling the commit CTA mid-set after real taps.
        MockSession(sets: 2);
        var cut = SeedResumeThenRender();
        cut.WaitForState(() => cut.FindAll(".gs-counter-hero").Count > 0);

        var plus = cut.Find(".gs-plus-zone");
        plus.Click();
        plus.Click();
        plus.Click();
        Norm(cut.Find(".gs-counter-hero").TextContent).Should().Be("3/8");

        OfflineStatus.MarkOffline();
        cut.WaitForState(() => cut.FindAll(".gs-offline-banner").Count > 0, TimeSpan.FromSeconds(5));

        Norm(cut.Find(".gs-counter-hero").TextContent).Should().Be("3/8");
        cut.Find("button.gs-cta-done").HasAttribute("disabled").Should().BeFalse();

        cut.Find("button.gs-cta-done").Click();
        await WaitForPendingAsync(1);
        (await OfflineStore.CountPendingAsync()).Should().Be(1);
    }

    [Fact]
    public async Task OfflineOps_QueueThroughRealStack_AndDrainOverSyncEndpoint()
    {
        MockHttp.When(HttpMethod.Post, "*/sync")
            .Respond("application/json",
                """{"applied":2,"deduped":0,"failed":[],"idMap":[]}""");

        await GuidedSync.EnqueueCompleteSetAsync(SessionId, 1, 8, 60d, DateTimeOffset.UtcNow);
        await GuidedSync.EnqueueUndoSetAsync(SessionId, 1, DateTimeOffset.UtcNow);
        (await OfflineStore.CountPendingAsync()).Should().Be(2);

        // Queue contents: real actions + payload carries tap_ts (never the server clock).
        var queued = await OfflineStore.PeekQueueAsync(10);
        queued.Select(op => op.Action).Should()
            .BeEquivalentTo(new[] { "complete_set", "undo_set" });
        queued.Should().AllSatisfy(op => op.Payload.Should().Contain("\"tap_ts\""));

        var engine = Services.GetRequiredService<Healthspan.Offline.SyncEngine>();
        var applied = await engine.DrainAsync(CancellationToken.None);

        applied.Should().Be(2);
        (await OfflineStore.CountPendingAsync()).Should().Be(0);
    }

    // ---------- finish + summary ----------

    [Fact]
    public async Task FinishSheet_CompletesSession_AndSummaryLandsInContext()
    {
        MockSession(sets: 1, setsDone: 1); // last set already done ⇒ AllDone on resume
        var cut = SeedResumeThenRender();

        cut.WaitForState(() => cut.FindAll("button.gs-fab").Count > 0);
        cut.Find("button.gs-fab").GetAttribute("class").Should().Contain("gs-fab-glow");
        cut.Find("p.gs-all-done").TextContent.Should().Contain("Todas las series hechas");

        cut.Find("button.gs-fab").Click();
        cut.WaitForState(() => cut.FindAll("[role='dialog']").Count > 0);

        var complete = cut.FindAll("[role='dialog'] button")
            .First(b => b.TextContent.Contains("Cerrar sesión"));
        MockHttp.When(HttpMethod.Post, $"*/workouts/{SessionId}/complete")
            .Respond(HttpStatusCode.NoContent);
        complete.Click();

        cut.WaitForState(() => cut.FindAll(".gs-summary").Count > 0, TimeSpan.FromSeconds(5));
        Norm(cut.Find(".gs-summary h2").TextContent).Should().Be("¡Entreno terminado! 💪");
        cut.FindAll(".gs-summary dt").Select(e => Norm(e.TextContent)).Should()
            .BeEquivalentTo(new[] { "Duración", "Series", "Adherencia" });
        // Adherencia = Σdone/Σplanned = 1/1 ⇒ 100%.
        cut.FindAll(".gs-summary dd").Select(e => Norm(e.TextContent)).Should().Contain(m => m.Contains("100%"));
        cut.Markup.Should().NotContain("catálogo", because: "el resumen final nunca es un catálogo");
    }

    [Fact]
    public async Task Finish_CompleteFails409_StillLandsInSummary()
    {
        MockSession(sets: 1, setsDone: 1);
        var cut = SeedResumeThenRender();

        cut.WaitForState(() => cut.FindAll("button.gs-fab").Count > 0);
        cut.Find("button.gs-fab").Click();
        cut.WaitForState(() => cut.FindAll("[role='dialog']").Count > 0);

        var complete = cut.FindAll("[role='dialog'] button")
            .First(b => b.TextContent.Contains("Cerrar sesión"));
        MockHttp.When(HttpMethod.Post, $"*/workouts/{SessionId}/complete")
            .Respond(HttpStatusCode.Conflict);
        complete.Click();

        cut.WaitForState(() => cut.FindAll(".gs-summary").Count > 0, TimeSpan.FromSeconds(5));
        Norm(cut.Find(".gs-summary h2").TextContent).Should().Be("¡Entreno terminado! 💪");
    }
}