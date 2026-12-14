using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using healthspan_fe_wasm_pwa;
using MudBlazor.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Healthspan.Authentication;
using Healthspan.Offline;
using Blazored.LocalStorage;
using healthspan_fe_wasm_pwa.Shared;
using healthspan_fe_wasm_pwa.Services.Results;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddBlazoredLocalStorage();
// Re-register every Blazored service as singleton (Blazored registers them
// scoped; our app-wide singletons cannot consume scoped services). Their
// concrete types are internal, so we rewrite their own descriptors.
foreach (var d in builder.Services.Where(d =>
    d.ServiceType.FullName!.StartsWith("Blazored.LocalStorage")).ToList())
{
    builder.Services.Remove(d);
    builder.Services.Add(new ServiceDescriptor(
        d.ServiceType,
        d.ImplementationType ?? d.ServiceType,
        ServiceLifetime.Singleton));
}
builder.Services.AddAuthorizationCore();

// WASM has a single application scope; these services hold per-app state
// (JS interop, localStorage, HTTP handler chain). Registering them as
// singletons keeps the auth provider, its HttpClient/offline chain, and the
// CascadingAuthenticationState guard on ONE shared instance. With scoped
// registrations DI can hand out two auth providers and the sign-in notify
// never reaches the guard's instance → login bounces to /login?returnUrl=...
builder.Services.AddSingleton<TitleService>();
builder.Services.AddSingleton<AppStateService>();
// One instance per circuit: the Today page publishes the open session and the
// shell FAB reads it (DESIGN.md §5.2).
builder.Services.AddScoped<ActiveSessionState>();
builder.Services.AddSingleton<ThemeState>();

// ── Offline-first local store + sync ─────────────────────────────────────────
builder.Services.AddSingleton<InMemoryLocalStore>();
builder.Services.AddSingleton<SyncStatusService>();
builder.Services.AddSingleton<SyncCoordinator>();
builder.Services.AddSingleton<JsLocalStore>();
builder.Services.AddSingleton<ResilientLocalStore>();
builder.Services.AddSingleton<ILocalStore>(sp => sp.GetRequiredService<ResilientLocalStore>());
builder.Services.AddSingleton<LocalMutator>();
builder.Services.AddSingleton<GuidedSessionSyncService>();
builder.Services.AddSingleton<GuidedEntryService>(sp => new GuidedEntryService(
    sp.GetRequiredService<HttpClient>(),
    sp.GetRequiredService<ILocalStore>()));
builder.Services.AddSingleton<OfflineHttpHandler>();
builder.Services.AddSingleton<LazyOfflineHandler>();
builder.Services.AddSingleton<SyncEngine>(sp => new SyncEngine(
    () => sp.GetRequiredService<HttpClient>(),
    sp.GetRequiredService<ILocalStore>(),
    sp.GetRequiredService<SyncStatusService>()));

builder.Services.AddSingleton<IAccountManagement>(sp => sp.GetRequiredService<JwtAuthenticationStateProvider>());
builder.Services.AddSingleton<JwtAuthenticationStateProvider>(sp => new JwtAuthenticationStateProvider(sp));
builder.Services.AddSingleton<AuthenticationStateProvider>(provider => provider.GetRequiredService<JwtAuthenticationStateProvider>());

builder.Services.AddSingleton(sp =>
{
	var baseAddress = builder.Configuration["HealthspanApiBaseAddress"] ?? "https://localhost:7278";
	var timeoutSeconds = int.TryParse(builder.Configuration["HealthspanApiTimeoutSeconds"], out var configuredTimeoutSeconds)
		? Math.Max(30, configuredTimeoutSeconds)
		: 300;

	var handler = sp.GetRequiredService<LazyOfflineHandler>();
	return new HttpClient(handler)
	{
		BaseAddress = new Uri(baseAddress),
		Timeout = TimeSpan.FromSeconds(timeoutSeconds)
	};
});
builder.Services.AddMudServices(MudAppConfig.Configure);
builder.Services.AddSingleton<HealthspanApiClient>();
builder.Services.AddSingleton<ActivityClient>();
builder.Services.AddSingleton<BillingClient>();
// Results KPI page (spec results-kpis-ux-t_33c412cf.md, t_e1eef40f). API PR
// #27 is not merged yet, so Development runs the fixtures client (every state
// demoable end-to-end); any other environment wires the real client — the
// committed appsettings.json keeps ResultsUseFixtures=false, so production
// never ships mock KPI data.
var resultsUseFixtures = string.Equals(
    builder.Configuration["ResultsUseFixtures"], "true", StringComparison.OrdinalIgnoreCase);
builder.Services.AddSingleton<IResultsClient>(sp => resultsUseFixtures
    ? new ResultsFixtures()
    : new ResultsApiClient(sp.GetRequiredService<HttpClient>()));
// CSV import job tracker (202 + polling contract, t_c1f8e6ac): singleton so
// the job survives navigation and a reload re-attaches from localStorage.
builder.Services.AddSingleton<CsvImportTracker>();

await builder.Build().RunAsync();
