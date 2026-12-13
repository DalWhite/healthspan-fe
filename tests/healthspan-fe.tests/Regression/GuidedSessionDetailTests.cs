using Bunit;
using FluentAssertions;
using healthspan_fe.tests.Infrastructure;
using healthspan_fe_wasm_pwa;
using healthspan_fe_wasm_pwa.Components.Guided;
using healthspan_fe_wasm_pwa.Pages.Training;
using Microsoft.AspNetCore.Components;
using RichardSzalay.MockHttp;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace healthspan_fe.tests.Regression;

/// <summary>
/// FE3 (t_490bc738) — exercise detail sheet (frame C), the generic muscle
/// silhouette with its mandatory legend (D7) and the FIX-3 a11y pass on the
/// session page (real back button with a name, sheets as dialogs). The sheet
/// must open from both entry points: the active SlotCard and the completed
/// session summary (frame J).
/// </summary>
public class GuidedSessionDetailTests : BlazorTestBase
{
    private static readonly Guid SessionId = Guid.NewGuid();

    // ---------- fixtures ----------

    private static GuidedSessionSlotResource Slot(string? imageRoute = null, string? tip = null) => new()
    {
        SlotId = 1,
        Order = 1,
        ExerciseTypeId = 5,
        Name = "Sentadilla",
        ImageRoute = imageRoute,
        Sets = 3,
        Reps = 8,
        LoadKg = 60d,
        RestSeconds = 90,
        Tip = tip,
        Muscles = new GuidedSessionSlotMusclesResource
        {
            Primary = ["chest", "side-delts"],
            Secondary = ["front-delts"],
        },
    };

    private static string SessionJson(string state = "active", int sets = 3, int setsDone = 0)
    {
        var loadKg = (60d).ToString(CultureInfo.InvariantCulture);
        var done = (setsDone >= sets).ToString().ToLowerInvariant();
        return $$""""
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
                  "sets": {{sets}}, "reps": 8, "loadKg": {{loadKg}},
                  "restSeconds": 90, "tip": "Baja controlada, rodillas fuera.",
                  "muscles": { "primary": ["quads", "glutes"], "secondary": ["hamstrings"] }
                }
              ],
              "progress": [
                { "slotId": 1, "setsDone": {{setsDone}}, "repsLast": null, "done": {{done}} }
              ],
              "totals": { "setsPlanned": {{sets}}, "setsDone": {{setsDone}} }
            }
            """";
    }

    private void MockSession(string state = "active", int sets = 3, int setsDone = 0) =>
        MockHttp.When(HttpMethod.Get, $"*/Sessions/{SessionId}")
            .Respond("application/json", SessionJson(state, sets, setsDone));

    private async Task SeedResumeAsync()
    {
        var key = $"guided-session:{DateOnly.FromDateTime(DateTime.Today):yyyy-MM-dd}";
        await OfflineStore.CacheResponseAsync(key, 200, "application/json", SessionId.ToString());
    }

    private IRenderedComponent<Session> SeedResumeThenRender()
    {
        SeedResumeAsync().GetAwaiter().GetResult();
        return RenderComponent<Session>();
    }

    private static string Norm(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    // ---------- DetailSheet (frame C) ----------

    [Fact]
    public void DetailSheet_HeroPhoto_RealAlt_LabelsDialog()
    {
        var closed = 0;
        var cut = RenderComponent<DetailSheet>(p => p
            .Add(x => x.Slot, Slot("/api/exercises/5/image"))
            .Add(x => x.SetsDone, 1)
            .Add(x => x.OnClose, EventCallback.Factory.Create(this, () => closed++)));

        var dialog = cut.Find("div.gs-detail");
        dialog.GetAttribute("role").Should().Be("dialog");
        dialog.GetAttribute("aria-modal").Should().Be("true");
        dialog.GetAttribute("aria-labelledby").Should().Be("gs-detail-title");
        cut.Find("#gs-detail-title").TextContent.Should().Be("Sentadilla");

        // Real alt text and the URL comes ONLY from ImageRoute (t_b67627aa).
        var img = cut.Find("img.gs-detail-hero");
        img.GetAttribute("src").Should().Be("/api/exercises/5/image");
        img.GetAttribute("alt").Should().Be("Foto del ejercicio Sentadilla");
    }

    [Fact]
    public void DetailSheet_NoPhoto_RendersHairlinePlaceholderAndNoImg()
    {
        var cut = RenderComponent<DetailSheet>(p => p
            .Add(x => x.Slot, Slot(null))
            .Add(x => x.SetsDone, 0));

        cut.FindAll("img").Should().BeEmpty();
        cut.Find(".gs-detail-hero.gs-detail-hero-empty")
            .GetAttribute("aria-hidden").Should().Be("true");
    }

    [Fact]
    public void DetailSheet_ShowsMetaTipAndSetsDone()
    {
        var cut = RenderComponent<DetailSheet>(p => p
            .Add(x => x.Slot, Slot(tip: "Baja controlada, rodillas fuera."))
            .Add(x => x.SetsDone, 2));

        Norm(cut.Find("p.gs-detail-meta").TextContent)
            .Should().Be("3 × 8 reps · 60 kg · 2 de 3 series hechas");
        Norm(cut.Find("p.gs-detail-tip-label").TextContent).Should().Be("Nota del coach");
        Norm(cut.Find("p.gs-detail-tip-body").TextContent)
            .Should().Be("Baja controlada, rodillas fuera.");
    }

    [Fact]
    public void DetailSheet_ClosesViaButtonEscapeAndBackdrop()
    {
        var closed = 0;
        var cut = RenderComponent<DetailSheet>(p => p
            .Add(x => x.Slot, Slot())
            .Add(x => x.SetsDone, 0)
            .Add(x => x.OnClose, EventCallback.Factory.Create(this, () => closed++)));

        // ✕ with an accessible name (FIX-3: real button, never a bare glyph).
        var close = cut.Find("button.gs-detail-close");
        close.GetAttribute("aria-label").Should().Be("Cerrar detalle");
        close.Click();
        closed.Should().Be(1);

        // Escape while focus lives inside the sheet.
        cut.Find("div.gs-detail").KeyDown("Escape");
        closed.Should().Be(2);

        // Backdrop click.
        cut.Find(".gs-sheet-backdrop").Click();
        closed.Should().Be(3);
    }

    // ---------- MuscleSilhouette (D7) ----------

    [Fact]
    public void MuscleSilhouette_LegendAlwaysPresent_FigureAriaHidden()
    {
        var cut = RenderComponent<MuscleSilhouette>(p => p
            .Add(x => x.Primary, new List<string> { "chest", "side-delts" })
            .Add(x => x.Secondary, new List<string> { "front-delts" }));

        // D7: the figure is generic and decorative; the legend is the truth.
        cut.Find(".gs-muscle-figs").GetAttribute("aria-hidden").Should().Be("true");
        cut.FindAll("svg.gs-sil").Should().HaveCount(2); // front + back

        var legend = Norm(cut.Find("p.gs-muscle-legend").TextContent);
        legend.Should().Contain("Primario: Pecho · Deltoides lateral");
        legend.Should().Contain("Secundario: Deltoides anterior");
    }

    [Fact]
    public void MuscleSilhouette_BothSideSlug_PaintsOnBothFigures()
    {
        var cut = RenderComponent<MuscleSilhouette>(p => p
            .Add(x => x.Primary, new List<string> { "side-delts" }));

        // side-delts is Side=both: the .prim region lands on front AND back.
        cut.FindAll("svg.gs-sil g.prim").Should().HaveCount(2);
        Norm(cut.Find("p.gs-muscle-legend").TextContent)
            .Should().Be("Primario: Deltoides lateral");
    }

    [Fact]
    public void MuscleSilhouette_UnknownSlug_FallsBackToRawSlugInLegend()
    {
        var cut = RenderComponent<MuscleSilhouette>(p => p
            .Add(x => x.Primary, new List<string> { "mystery-muscle" }));

        Norm(cut.Find("p.gs-muscle-legend").TextContent)
            .Should().Be("Primario: mystery-muscle");
        cut.FindAll("svg.gs-sil g.prim").Should().BeEmpty();
    }

    // ---------- Session page: FIX-3 + both entry points ----------

    [Fact]
    public void SessionPage_BackButton_IsRealButtonWithAccessibleName()
    {
        MockSession();
        var cut = SeedResumeThenRender();

        cut.WaitForState(() => cut.FindAll(".gs-counter-hero").Count > 0);
        var back = cut.Find("button.gs-back");
        back.GetAttribute("aria-label").Should().Be("Volver a Hoy");
        back.GetAttribute("type").Should().Be("button");
    }

    [Fact]
    public void SessionPage_DetailSheet_OpensFromSlotCard()
    {
        MockSession();
        var cut = SeedResumeThenRender();

        cut.WaitForState(() => cut.FindAll(".gs-slot-detail").Count > 0);
        cut.Find("button.gs-slot-detail").Click();

        cut.WaitForState(() => cut.FindAll("div.gs-detail").Count > 0, TimeSpan.FromSeconds(5));
        var detail = cut.Find("div.gs-detail");
        detail.GetAttribute("role").Should().Be("dialog");
        detail.GetAttribute("aria-labelledby").Should().Be("gs-detail-title");
        cut.Find("#gs-detail-title").TextContent.Should().Be("Sentadilla");
        // Tip comes from the API (Notes with Description fallback, PR #41).
        Norm(cut.Find("p.gs-detail-tip-body").TextContent)
            .Should().Be("Baja controlada, rodillas fuera.");
        // Silhouette + mandatory legend render inside the sheet.
        cut.FindAll("svg.gs-sil").Should().HaveCount(2);
        Norm(cut.Find("p.gs-muscle-legend").TextContent).Should().Contain("Primario:");
    }

    [Fact]
    public async Task SessionPage_DetailSheet_OpensFromCompletedSummary()
    {
        MockSession(sets: 1, setsDone: 1);
        var cut = SeedResumeThenRender();

        cut.WaitForState(() => cut.FindAll("button.gs-fab").Count > 0);
        cut.Find("button.gs-fab").Click();
        cut.WaitForState(() => cut.FindAll("[role='dialog']").Count > 0);

        var complete = cut.FindAll("[role='dialog'] button")
            .First(b => b.TextContent.Contains("Cerrar sesión"));
        MockHttp.When(HttpMethod.Post, $"*/workouts/{SessionId}/complete")
            .Respond(HttpStatusCode.NoContent);
        complete.Click();

        cut.WaitForState(() => cut.FindAll(".gs-summary").Count > 0, TimeSpan.FromSeconds(5));

        // Frame J entry point: each exercise of the summary opens the sheet.
        var exercise = cut.Find("button.gs-summary-exercise");
        exercise.GetAttribute("aria-label").Should().Be("Ver detalle de Sentadilla");
        exercise.Click();

        cut.WaitForState(() => cut.FindAll("div.gs-detail").Count > 0, TimeSpan.FromSeconds(5));
        var detail = cut.Find("div.gs-detail");
        detail.GetAttribute("role").Should().Be("dialog");
        cut.Find("#gs-detail-title").TextContent.Should().Be("Sentadilla");
        Norm(cut.Find("p.gs-detail-meta").TextContent)
            .Should().Contain("1 de 1 series hechas");
    }
}