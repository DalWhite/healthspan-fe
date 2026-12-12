using System.Collections.Generic;
using Bunit;
using FluentAssertions;
using healthspan_fe.tests.Infrastructure;
using healthspan_fe_wasm_pwa.Components.Guided;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace healthspan_fe.tests.Regression;

/// <summary>
/// FE1 entry states (t_eb7cabd4): the copies are literal from handoff §7 and
/// the hi-fi frames A/B/I; the coach chip always carries its text (the pen is
/// aria-hidden and never the sole carrier of information) and only shows when
/// the routine is coach-signed.
/// </summary>
public class GuidedEntryUiTests : BlazorTestBase
{
    [Fact]
    public void FrameA_RendersPlanTitleMetaThumbsAndStartCta()
    {
        var cut = RenderComponent<ActivationCard>(parameters => parameters
            .Add(x => x.State, GuidedEntryState.Ready)
            .Add(x => x.RoutineName, "Empuje")
            .Add(x => x.MetaLine, "5 ejercicios · 14 series")
            .Add(x => x.ThumbRoutes, new List<string?> { "/img/1.png", "/img/2.png", null })
            .Add(x => x.ExtraCount, 2));

        cut.Find("h2").TextContent.Trim().Should().Be("Plan de hoy · Empuje");
        cut.Find(".hs-guided-meta").TextContent.Trim().Should().Be("5 ejercicios · 14 series");

        // Mini-hilo: dos fotos + placeholder de hairline, y el resto como «+2».
        cut.FindAll("img.hs-guided-thumb").Count.Should().Be(2);
        cut.FindAll(".hs-guided-thumb-placeholder").Count.Should().Be(1);
        cut.Find(".hs-guided-thumb-more").TextContent.Trim().Should().Be("+2");

        var cta = cut.Find("button.hs-cta-guided");
        cta.TextContent.Trim().Should().Be("▶ Empezar sesión de hoy");
    }

    [Fact]
    public void CoachChip_OnlyWhenSigned_AndPenIconIsAriaHidden()
    {
        var signed = RenderComponent<ActivationCard>(parameters => parameters
            .Add(x => x.State, GuidedEntryState.Ready)
            .Add(x => x.RoutineName, "Tirón")
            .Add(x => x.CoachSigned, true)
            .Add(x => x.CoachName, "LAURA"));

        var chip = signed.Find(".hs-signed-chip");
        // El ✍ es decorativo (aria-hidden); el texto es el portador único de la
        // información, así que se normaliza el whitespace entre spans.
        var chipText = System.Text.RegularExpressions.Regex.Replace(chip.TextContent, @"\s+", " ").Trim();
        chipText.Should().Be("✍ FIRMADO POR LAURA");
        signed.Find(".hs-signed-chip-icon").GetAttribute("aria-hidden").Should().Be("true");

        var unsigned = RenderComponent<ActivationCard>(parameters => parameters
            .Add(x => x.State, GuidedEntryState.Ready)
            .Add(x => x.RoutineName, "Tirón")
            .Add(x => x.CoachSigned, false)
            .Add(x => x.CoachName, "LAURA"));

        unsigned.FindAll(".hs-signed-chip").Count.Should().Be(0);
    }

    [Fact]
    public void SessionActive_RendersContinueCta()
    {
        var cut = RenderComponent<ActivationCard>(parameters => parameters
            .Add(x => x.State, GuidedEntryState.Ready)
            .Add(x => x.RoutineName, "Empuje")
            .Add(x => x.SessionActive, true));

        cut.Find("button.hs-cta-guided").TextContent.Trim().Should().Be("▶ Seguir sesión en curso");
    }

    [Fact]
    public void PlanEmpty_RendersLiteralCopyAndRoutinesCta()
    {
        var seenRoutines = false;
        var cut = RenderComponent<ActivationCard>(parameters => parameters
            .Add(x => x.State, GuidedEntryState.PlanEmpty)
            .Add(x => x.OnSeeRoutines, EventCallback.Factory.Create(this, () => seenRoutines = true)));

        cut.Find("h2").TextContent.Trim().Should().Be("Aún no hay entreno de hoy");
        cut.Find(".hs-guided-copy").TextContent.Trim().Should().Be(
            "Tu coach todavía no ha programado esta rutina. Cuando lo haga, aparecerá aquí.");

        var cta = cut.Find("button");
        cta.TextContent.Trim().Should().Be("Ver mis rutinas");
        cta.Click();
        seenRoutines.Should().BeTrue();
    }

    [Fact]
    public void Loading_RendersLoadingCopy()
    {
        var cut = RenderComponent<ActivationCard>(parameters => parameters
            .Add(x => x.State, GuidedEntryState.Loading));

        cut.Find(".hs-guided-loading").TextContent.Trim().Should().Be("Cargando entrenamiento…");
    }

    [Fact]
    public void Error_RendersMessageAndRetry()
    {
        var started = 0;
        var cut = RenderComponent<ActivationCard>(parameters => parameters
            .Add(x => x.State, GuidedEntryState.Error)
            .Add(x => x.ErrorMessage, "No se pudo cargar el plan de hoy.")
            .Add(x => x.OnStart, EventCallback.Factory.Create(this, () => started++)));

        cut.Find(".hs-guided-error").TextContent.Trim().Should().Be("No se pudo cargar el plan de hoy.");
        var retry = cut.Find("button");
        retry.TextContent.Trim().Should().Be("Reintentar");
        retry.Click();
        started.Should().Be(1);
    }

    [Fact]
    public void CompletedCard_RendersLiteralCopyAndHistoryCta_NoNewSession()
    {
        var sawHistory = false;
        var cut = RenderComponent<CompletedCard>(parameters => parameters
            .Add(x => x.OnSeeHistory, EventCallback.Factory.Create(this, () => sawHistory = true)));

        cut.Find("h2").TextContent.Trim().Should().Be("Fin del entreno — ya está en tu Historial");
        var cta = cut.Find("button");
        cta.TextContent.Trim().Should().Be("Ver en Historial");
        cta.Click();
        sawHistory.Should().BeTrue();
    }
}