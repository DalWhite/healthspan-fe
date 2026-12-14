using Bunit;
using FluentAssertions;
using Xunit;
using healthspan_fe_wasm_pwa.Shared;
using healthspan_fe.tests.Infrastructure;

namespace healthspan_fe.tests.Regression;

/// <summary>
/// FINDING-2 (QA 13-dic, t_d3cb7129): the offline/sync chip must speak Spanish
/// (DESIGN.md §7/D6). Regression guard for the copy unification (t_e05cdff8):
/// the EN strings "SYNCED"/"OFFLINE" flagged by the audit must never come back.
/// </summary>
public class SyncStatusIndicatorTests : BlazorTestBase
{
    [Fact]
    public void Synced_HidesTheChip()
    {
        // Design: no badge when everything is saved. The "Sincronizado"
        // defensive label (default branch of the Label switch) never reaches
        // the DOM because the chip is not rendered in the Synced state.
        var cut = RenderComponent<SyncStatusIndicator>();

        cut.FindAll("span.hs-sync-status").Should().BeEmpty();
        cut.Markup.Should().NotContain("SYNCED");
    }

    [Fact]
    public void Offline_ShowsSpanishLabelAndTooltip()
    {
        OfflineStatus.MarkOffline();

        var cut = RenderComponent<SyncStatusIndicator>();
        var chip = cut.Find("span.hs-sync-status");

        chip.TextContent.Should().Contain("SIN CONEXIÓN");
        chip.GetAttribute("title").Should().Be(
            "Sin conexión. Tu entreno se guarda en este dispositivo y se sincroniza automáticamente.");
        cut.Markup.Should().NotContain("OFFLINE");
    }

    [Fact]
    public void Pending_ShowsCountInSpanish()
    {
        OfflineStatus.MarkOffline();
        OfflineStatus.SetPendingCount(3);

        var cut = RenderComponent<SyncStatusIndicator>();

        cut.Find("span.hs-sync-status").TextContent.Should().Contain("PENDIENTE (3)");
    }

    [Fact]
    public void Syncing_ShowsSpanishLabel()
    {
        OfflineStatus.SetSyncing(true);

        var cut = RenderComponent<SyncStatusIndicator>();

        cut.Find("span.hs-sync-status").TextContent.Should().Contain("SINCRONIZANDO…");
    }

    [Fact]
    public void Problem_ShowsSpanishLabel()
    {
        OfflineStatus.MarkSyncProblem(true);

        var cut = RenderComponent<SyncStatusIndicator>();

        cut.Find("span.hs-sync-status").TextContent.Should().Contain("PROBLEMA (reintentar)");
    }
}