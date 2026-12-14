using Bunit;
using Bunit.TestDoubles;
using Blazored.LocalStorage;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using NSubstitute;
using RichardSzalay.MockHttp;
using System.Globalization;
using Xunit;
using healthspan_fe_wasm_pwa.Shared;

namespace healthspan_fe.tests.Infrastructure;

/// <summary>
/// Base class for bUnit component tests.
/// Registers common services (MudBlazor, MockHttp, TitleService, AppStateService etc.)
/// so individual test classes can focus on the component under test.
/// </summary>
public abstract class BlazorTestBase : BunitContext, IAsyncLifetime
{
    protected MockHttpMessageHandler MockHttp { get; }
    protected TitleService TitleService { get; }
    protected Bunit.TestDoubles.BunitAuthorizationContext AuthContext { get; }

    // MudBlazor 9 registers services that only implement IAsyncDisposable
    // (e.g. PointerEventsNoneService). xUnit calls the synchronous Dispose()
    // otherwise, which throws InvalidOperationException while tearing down
    // the DI container. Route disposal through BunitContext's async path.
    Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync() => await DisposeAsync();

    // Offline stack (FE2, t_625ea032): exposed so tests can enqueue through
    // the real GuidedSessionSyncService and drain through the real SyncEngine
    // (which posts over the same HttpClient MockHttp intercepts).
    protected Healthspan.Offline.InMemoryLocalStore OfflineStore { get; }
    protected Healthspan.Offline.SyncStatusService OfflineStatus { get; }
    protected GuidedSessionSyncService GuidedSync { get; }

    protected BlazorTestBase()
    {
        // Production WASM runs with InvariantGlobalization=true, so components
        // format numbers in the invariant culture no matter the developer's
        // locale. Pin the same culture here so a local es_ES host doesn't
        // render "2.560 kg" while the asserts expect the production "2,560 kg".
        // (t_bce02313 / t_fad6e6aa)
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        // bUnit's default wait ceiling is 1 s. Under full-suite load the render
        // that carries async data can legitimately take longer, which showed up
        // as flaky WaitFor* timeouts (RegisterActivityTests/ProfilePageTests/
        // WorkoutsPageTests) in full-suite runs. Raise the ceiling for every
        // WaitFor* helper that does not pass an explicit timeout.
        DefaultWaitTimeout = TimeSpan.FromSeconds(10);

        MockHttp = new MockHttpMessageHandler();
        TitleService = new TitleService();

        var httpClient = MockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("https://localhost:7278/");

        MockHttp.When("/Users/roles")
            .Respond("application/json", "[]");

        // FE1 (t_eb7cabd4): the guided entry card loads today's plan on init.
        // Default to an empty plan so existing page tests keep rendering
        // without mocking it (empty plan => card stays Hidden); tests that
        // exercise the entry states mock /Routines/plan explicitly.
        MockHttp.When(HttpMethod.Get, "*/Routines/plan*")
            .Respond("application/json", "[]");

        // Register via factory so the DI container OWNS the HttpClient and disposes it
        // when TestContext.Dispose() runs. Registering the instance directly
        // (AddSingleton(instance)) leaves it undisposed; a leaked HttpClient that has
        // already served a request can deadlock the next test's async submit chain.
        Services.AddSingleton(_ => httpClient);
        Services.AddSingleton(TitleService);
        Services.AddSingleton(new AppStateService(httpClient));
        Services.AddSingleton(new ThemeState());
        Services.AddSingleton(new ActiveSessionState());
        Services.AddSingleton(new HealthspanApiClient(httpClient));
        Services.AddSingleton(new ActivityClient(httpClient));
        Services.AddSingleton(new BillingClient(httpClient));

        // Offline layer: MainLayout injects these; tests exercise the same
        // code paths with the in-memory store (no JS/SQLite needed).
        OfflineStore = new Healthspan.Offline.InMemoryLocalStore();
        OfflineStatus = new Healthspan.Offline.SyncStatusService();
        GuidedSync = new GuidedSessionSyncService(OfflineStore, OfflineStatus);
        var offlineStore = OfflineStore;
        var offlineStatus = OfflineStatus;
        var offlineCoordinator = new Healthspan.Offline.SyncCoordinator();
        Services.AddSingleton<Healthspan.Offline.ILocalStore>(offlineStore);
        Services.AddSingleton(offlineStatus);
        Services.AddSingleton(offlineCoordinator);
        Services.AddSingleton(new Healthspan.Offline.LocalMutator(
            offlineStore, offlineStatus));
        Services.AddSingleton(new Healthspan.Offline.SyncEngine(
            () => httpClient, offlineStore, offlineStatus));

        // Guided session entry (FE1, t_eb7cabd4): TodayWorkout and MyRoutines
        // inject this. The mock HTTP handler answers unmocked URLs with a
        // 404, so the entry card settles into its error state unless a test
        // mocks /Routines/plan explicitly.
        Services.AddSingleton(new GuidedEntryService(httpClient, offlineStore));

        // Guided session core (FE2, t_625ea032): Session.razor injects this to
        // enqueue complete_set/undo_set taps through the same offline stack.
        Services.AddSingleton(GuidedSync);

        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        var syncLocalStorage = Substitute.For<ISyncLocalStorageService>();
        syncLocalStorage.ContainKey(Arg.Any<string>()).Returns(false);
        Services.AddSingleton(syncLocalStorage);
        // CSV import tracker (Settings + layout pill). The substituted storage
        // reports no stored job, so AttachAsync is a no-op by default.
        Services.AddSingleton<Healthspan.Authentication.IAccountManagement>(
            Substitute.For<Healthspan.Authentication.IAccountManagement>());
        Services.AddSingleton<CsvImportTracker>();
        Services.AddMudServices(MudAppConfig.Configure);

        // Auth
        AuthContext = this.AddAuthorization();
        AuthContext.SetAuthorized("test@healthspan.dev");

        // MudBlazor needs JSInterop stubs
        // bUnit 2.x: a matched SetupVoid with no configured result throws
        // JSRuntimeInvocationNotSet when invoked (JSRuntimeMode.Loose only
        // covers *unmatched* calls), so every MudBlazor interop stub must be
        // completed with an explicit void result.
        JSInterop.SetupVoid("mudPopover.initialize", _ => true).SetVoidResult();
        JSInterop.SetupVoid("mudScrollManager.lockScroll", _ => true).SetVoidResult();
        JSInterop.SetupVoid("mudScrollManager.unlockScroll", _ => true).SetVoidResult();
        JSInterop.SetupVoid("mudKeyInterceptor.connect", _ => true).SetVoidResult();
        JSInterop.SetupVoid("mudKeyInterceptor.disconnect", _ => true).SetVoidResult();
        JSInterop.SetupVoid("mudElementRef.saveFocus", _ => true).SetVoidResult();
        JSInterop.SetupVoid("mudElementRef.restoreFocus", _ => true).SetVoidResult();
        JSInterop.SetupVoid("mudScrollSpy.spying", _ => true).SetVoidResult();
        JSInterop.SetupVoid("mudScrollSpy.unspy", _ => true).SetVoidResult();
        JSInterop.SetupVoid("mudResizeListener.listenForResize", _ => true).SetVoidResult();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }
}
