using Bunit;
using Bunit.TestDoubles;
using AngleSharp.Dom;
using FluentAssertions;
using System.Linq;
using System.Net;
using healthspan_fe.tests.Infrastructure;
using healthspan_fe_wasm_pwa.Components;
using healthspan_fe_wasm_pwa.Pages.ExerciseTypes;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RichardSzalay.MockHttp;
using Xunit;

namespace healthspan_fe.tests.Regression;

public class ExerciseTypesPageTests : BlazorTestBase
{
    [Fact]
    public void Renders_ExerciseTypes_Page()
    {
        ConfigureCatalogResponses();

        var cut = Render<healthspan_fe_wasm_pwa.Pages.ExerciseTypes.ExerciseTypes>();

        cut.WaitForAssertion(() =>
        {
            cut.Markup.Should().Contain("Sit Up");
            cut.Markup.Should().Contain("bodyweight");
            cut.Markup.Should().Contain("1 variante");
            cut.Markup.Should().Contain("Filtros");
            cut.FindAll(".exercise-card").Should().HaveCount(1);

            // DESIGN.md §5.6: the card is one tap target — photo, canonical
            // name and a single meta line. No chips, no buttons, no menus.
            var card = cut.Find(".exercise-card");
            card.GetAttribute("role").Should().Be("link");
            card.GetAttribute("tabindex").Should().Be("0");
            card.QuerySelectorAll("button").Should().BeEmpty(
                "the library card must not carry controls; the detail page owns them");
            card.QuerySelectorAll(".mud-chip").Should().BeEmpty();
            card.QuerySelector("img").GetAttribute("loading").Should().Be("lazy");
            card.QuerySelector("img").GetAttribute("decoding").Should().Be("async");
            cut.Find(".hs-et-card-meta").TextContent
                .Should().Contain("1 variante", "variation count, not variation chips");

            cut.FindAll("button[aria-label^='Ver estadísticas']").Should().BeEmpty();
            cut.FindAll(".hs-et-card-menu").Should().BeEmpty();
            cut.FindAll(".hs-et-variation-toggle").Should().BeEmpty();
            cut.FindAll("button[aria-label='Create exercise for today']").Should().BeEmpty();
            cut.FindAll("button[aria-label='Add to favorites'], button[aria-label='Remove from favorites']")
                .Should().BeEmpty("favouriting lives on the exercise detail hero, not on the card");
        }, timeout: TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void Search_WithNoMatch_ShowsFilterAwareEmptyState()
    {
        ConfigureCatalogResponses();
        var cut = Render<healthspan_fe_wasm_pwa.Pages.ExerciseTypes.ExerciseTypes>();

        var search = cut.WaitForElement("input[placeholder='Busca ejercicios, variaciones o etiquetas...']");
        search.Input("not-in-this-catalog");

        cut.WaitForAssertion(() =>
        {
            cut.Markup.Should().Contain("Sin coincidencias");
            cut.Markup.Should().Contain("Borrar filtros");
            cut.FindAll(".exercise-card").Should().BeEmpty();
        });
    }

    [Fact]
    public void Library_Preserves_Search_State_And_Passes_ReturnRoute()
    {
        ConfigureCatalogResponses();
        var navigationManager =
            Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        navigationManager.NavigateTo("https://localhost/training/library");

        var cut = Render<
            healthspan_fe_wasm_pwa.Pages.ExerciseTypes.ExerciseTypes>();
        var search = cut.WaitForElement(
            "input[placeholder='Busca ejercicios, variaciones o etiquetas...']");
        var appState = Services.GetRequiredService<AppStateService>();
        search.Input("Romanian");

        cut.WaitForAssertion(() =>
        {
            appState.ExerciseLibraryView.Search.Should().Be("Romanian");
            cut.FindAll(".exercise-card").Should().ContainSingle();
        });
        cut.Find(".exercise-card").Click();

        cut.WaitForAssertion(() =>
            navigationManager.Uri.Should().Contain(
                "/training/library/1?returnUrl=%2Ftraining%2Flibrary"));

        cut.Dispose();
        navigationManager.NavigateTo("https://localhost/training/library");
        var restored = Render<
            healthspan_fe_wasm_pwa.Pages.ExerciseTypes.ExerciseTypes>();

        restored.WaitForAssertion(() =>
            restored.Find(
                    "input[placeholder='Busca ejercicios, variaciones o etiquetas...']")
                .GetAttribute("value")
                .Should().Be("Romanian"));
    }

    [Fact]
    public void TrainedExerciseTypes_Page_Requests_TrainedEndpoint_And_Renders_Only_Trained()
    {
        ConfigureCatalogResponses();
        MockHttp.When("/ExerciseTypes/trained")
            .Respond("application/json", """
                [
                    {
                      "id": 1,
                      "name": "Sit Up",
                      "description": "Base sit-up pattern",
                      "imageRoute": "https://cdn.example.test/sit-up.jpg",
                      "muscleAssignments": [
                        { "muscleId": 11, "role": "Primary", "sortOrder": 1 }
                      ],
                      "isFavourite": false,
                      "parentExerciseTypeId": null,
                      "tags": [
                        { "name": "bodyweight", "category": "equipment" }
                      ]
                    }
                ]
            """);

        var cut = Render<TrainedExerciseTypes>();

        cut.WaitForAssertion(() =>
        {
            cut.Markup.Should().Contain("Sit Up");
            cut.Markup.Should().NotContain("Romanian Sit Up");
            cut.FindAll(".exercise-card").Should().HaveCount(1);
        }, timeout: TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void CreateExerciseType_NameBlur_EmptyName_ShowsInlineError()
    {
        ConfigureCatalogResponses();

        var renderer = RenderCreatePage();

        var nameInput = renderer.WaitForElement("input.mud-input-slot", timeout: TimeSpan.FromSeconds(10));
        nameInput.Blur();

        renderer.WaitForAssertion(() =>
        {
            renderer.Markup.Should().Contain("El nombre es obligatorio.");
            renderer.Markup.Should().Contain("mud-input-error");
        }, timeout: TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void CreateExerciseType_NameBlur_TooShortName_ShowsSpecificInlineError()
    {
        ConfigureCatalogResponses();

        var renderer = RenderCreatePage();

        var nameInput = renderer.WaitForElement("input.mud-input-slot", timeout: TimeSpan.FromSeconds(10));
        nameInput.Change("X");
        nameInput.Blur();

        renderer.WaitForAssertion(() =>
        {
            renderer.Markup.Should().Contain("El nombre debe tener al menos 2 caracteres.");
        }, timeout: TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void CreateExerciseType_NameBlur_DuplicateName_ShowsInlineAlreadyExists()
    {
        ConfigureCatalogResponses();

        var renderer = RenderCreatePage();

        var nameInput = renderer.WaitForElement("input.mud-input-slot", timeout: TimeSpan.FromSeconds(10));
        nameInput.Change("sit up");
        nameInput.Blur();

        // Debounced uniqueness check must surface the specific error next to the field.
        renderer.WaitForAssertion(() =>
        {
            renderer.Markup.Should().Contain("'sit up' ya existe. Elige otro nombre.");
        }, timeout: TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void CreateExerciseType_NameBlur_UniqueName_ShowsSuccessIndicator()
    {
        ConfigureCatalogResponses();

        var renderer = RenderCreatePage();

        var nameInput = renderer.WaitForElement("input.mud-input-slot", timeout: TimeSpan.FromSeconds(10));
        nameInput.Change("Burpee");
        nameInput.Blur();

        renderer.WaitForAssertion(() =>
        {
            renderer.FindAll(".mud-input-helper-text.mud-input-error").Should().BeEmpty();
            renderer.FindAll(".mud-input-adornment svg").Should().NotBeEmpty();
        }, timeout: TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void CreateExerciseType_FailedSubmit_PreservesUserInput()
    {
        ConfigureCatalogResponses();

        var postCall = MockHttp.Expect(HttpMethod.Post, "/ExerciseTypes")
            .Respond(HttpStatusCode.Conflict, "application/problem+json",
                """
                { "title": "An exercise type named 'Burpee' already exists.", "status": 409 }
                """);

        var renderer = RenderCreatePage();

        var nameInput = renderer.WaitForElement("input.mud-input-slot", timeout: TimeSpan.FromSeconds(10));
        nameInput.Change("Burpee");
        nameInput.Blur();

        // Drain the debounced inline uniqueness check before submitting: the name is
        // unique in the catalog so the client-side check passes, and the inline GET is
        // not left racing the submit POST on the shared MockHttp handler.
        renderer.WaitForAssertion(() =>
        {
            renderer.FindAll(".mud-input-helper-text.mud-input-error").Should().BeEmpty();
            renderer.FindAll(".mud-input-adornment svg").Should().NotBeEmpty();
        }, timeout: TimeSpan.FromSeconds(10));

        SelectPrimaryMuscle(renderer, "Abs");
        WaitForSaveFormEnabled(renderer);
        ClickSaveForm(renderer);

        // Explicit conditions, not wall-clock: the submit POST actually reached the
        // backend, then the backend error surfaced. WaitForSaveFormEnabled already gated
        // on the Save button being enabled, so the POST firing is the real precondition.
        renderer.WaitForAssertion(() =>
        {
            MockHttp.GetMatchCount(postCall).Should().Be(1);
            renderer.Markup.Should().Contain("already exists");
        }, timeout: TimeSpan.FromSeconds(30));

        // NN/g: never reset the form after a failed submit.
        renderer.Find("input.mud-input-slot").GetAttribute("value").Should().Be("Burpee");
    }

    [Fact]
    public void CreateExerciseType_Shows_Backend_ValidationError()
    {
        ConfigureCatalogResponses();

        var postCall = MockHttp.Expect(HttpMethod.Post, "/ExerciseTypes")
            .Respond(HttpStatusCode.BadRequest, "application/problem+json",
                """
                { "title": "An exercise type named 'Burpee' already exists.", "status": 400 }
                """);

        var renderer = RenderCreatePage();

        var nameInput = renderer.WaitForElement("input.mud-input-slot", timeout: TimeSpan.FromSeconds(10));
        nameInput.Change("Burpee");
        nameInput.Blur();

        // The name is unique in the catalog, so the inline check passes and the submit
        // reaches the backend. Draining the debounced inline GET first keeps it from
        // racing the submit POST on the shared MockHttp handler.
        renderer.WaitForAssertion(() =>
        {
            renderer.FindAll(".mud-input-helper-text.mud-input-error").Should().BeEmpty();
            renderer.FindAll(".mud-input-adornment svg").Should().NotBeEmpty();
        }, timeout: TimeSpan.FromSeconds(10));

        SelectPrimaryMuscle(renderer, "Abs");
        WaitForSaveFormEnabled(renderer);
        ClickSaveForm(renderer);

        // Explicit conditions, not wall-clock: the submit POST actually reached the
        // backend, then the backend validation error surfaced. WaitForSaveFormEnabled
        // already gated on the Save button being enabled, so the POST firing is the real precondition.
        renderer.WaitForAssertion(() =>
        {
            MockHttp.GetMatchCount(postCall).Should().Be(1);
            renderer.Markup.Should().Contain("already exists");
        }, timeout: TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void CreateExerciseType_PrimaryMuscleBlur_EmptySelection_ShowsInlineErrorNotAlert()
    {
        ConfigureCatalogResponses();

        var renderer = RenderCreatePage();

        // NN/g rule 5: the required-muscle error must be inline next to the field on blur,
        // never a snackbar/card-level alert.
        BlurPrimaryMuscleSelect(renderer);

        renderer.WaitForAssertion(() =>
        {
            renderer.Markup.Should().Contain("Selecciona al menos un músculo primario.");
            // The error must sit on the field control itself (inline), not in a card/snackbar alert.
            renderer.FindAll("div.mud-input-control.mud-input-error")
                .Should().Contain(e => e.TextContent.Contains("Selecciona al menos un músculo primario."));
            renderer.FindAll(".mud-alert").Should().BeEmpty();
        }, timeout: TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void CreateExerciseType_SaveWithoutPrimaryMuscle_ShowsInlineErrorAndBlocksSubmit()
    {
        ConfigureCatalogResponses();

        var renderer = RenderCreatePage();

        // Leave the muscles empty and leave the field: the inline error must appear on blur.
        BlurPrimaryMuscleSelect(renderer);
        renderer.WaitForAssertion(() =>
            renderer.Markup.Should().Contain("Selecciona al menos un músculo primario."),
            timeout: TimeSpan.FromSeconds(20));

        // Make the name valid, then attempt to save.
        var nameInput = renderer.WaitForElement("input.mud-input-slot", timeout: TimeSpan.FromSeconds(20));
        nameInput.Change("Burpee");
        nameInput.Blur();
        ClickSaveForm(renderer);

        renderer.WaitForAssertion(() =>
        {
            renderer.Markup.Should().Contain("Selecciona al menos un músculo primario.");
            renderer.FindAll("div.mud-input-control.mud-input-error")
                .Should().Contain(e => e.TextContent.Contains("Selecciona al menos un músculo primario."));
            renderer.FindAll(".mud-alert").Should().BeEmpty();
        }, timeout: TimeSpan.FromSeconds(20));

        // Submit must be blocked: no POST reaches the backend.
        MockHttp.VerifyNoOutstandingRequest();
    }

    [Fact]
    public void CreateExerciseType_PrimaryMuscleBlur_WithSelection_ShowsNoError()
    {
        ConfigureCatalogResponses();

        var renderer = RenderCreatePage();

        // Select a muscle first, then leave the field (close the popover = blur).
        // A valid selection must NOT raise the inline error (NN/g: only flag the real problem).
        SelectPrimaryMuscle(renderer, "Abs");

        renderer.WaitForAssertion(() =>
        {
            renderer.FindAll("div.mud-input-control.mud-input-error")
                .Should().NotContain(e => e.TextContent.Contains("Selecciona al menos un músculo primario."));
        }, timeout: TimeSpan.FromSeconds(20));
    }

    private Bunit.IRenderedComponent<Bunit.Rendering.ContainerFragment> RenderCreatePage()
        => Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<healthspan_fe_wasm_pwa.Pages.ExerciseTypes.CreateExerciseTypes>(1);
            builder.CloseComponent();
        });

    private static void SelectPrimaryMuscle(Bunit.IRenderedComponent<Bunit.Rendering.ContainerFragment> renderer, string muscleName)
    {
        IElement primarySelect = null;
        renderer.WaitForAssertion(() =>
        {
            var selects = renderer.FindAll("div.mud-input-control.mud-select");
            selects.Count.Should().BeGreaterThan(1);
            primarySelect = selects[1];
        }, timeout: TimeSpan.FromSeconds(10));
        primarySelect.MouseDown();

        // Open the popover, then click the option directly (a click issued inside a
        // WaitForAssertion retry loop can be swallowed by MudSelect's popover re-render).
        renderer.WaitForAssertion(
            () => renderer.FindAll(".mud-list-item").Should().NotBeEmpty(),
            timeout: TimeSpan.FromSeconds(15));
        renderer.FindAll(".mud-list-item")
            .First(item => item.TextContent.Trim() == muscleName).Click();

        // Confirm the selection actually registered before closing.
        renderer.WaitForAssertion(() =>
        {
            var option = renderer.FindAll(".mud-list-item")
                .First(item => item.TextContent.Trim() == muscleName);
            option.ClassList.Contains("mud-selected-item").Should().BeTrue();
        }, timeout: TimeSpan.FromSeconds(15));

        // Close the multi-select popover and confirm it is gone before submitting.
        // An open popover makes the Save click race MudSelect's focus-out re-render,
        // which intermittently deadlocks the submit chain on the bUnit sync context.
        primarySelect.MouseDown();
        renderer.WaitForAssertion(
            () => renderer.FindAll(".mud-list-item").Should().BeEmpty(),
            timeout: TimeSpan.FromSeconds(10));
    }

    private static void BlurPrimaryMuscleSelect(Bunit.IRenderedComponent<Bunit.Rendering.ContainerFragment> renderer)
    {
        // MudBlazor 9: CloseMenu re-focuses the input, so closing the dropdown alone never raises
        // OnBlur. The select's outer element listens for focusout and only forwards to OnBlur when
        // the menu is already closed, so the user "leaving the field" is a focusout event after
        // the dropdown has closed — that is what surfaces the inline error.
        IElement primarySelect = null;
        renderer.WaitForAssertion(() =>
        {
            var selects = renderer.FindAll("div.mud-input-control.mud-select");
            selects.Count.Should().BeGreaterThan(1);
            primarySelect = selects[1];
        }, timeout: TimeSpan.FromSeconds(10));

        primarySelect.MouseDown();
        renderer.WaitForAssertion(
            () => renderer.FindAll(".mud-list-item").Should().NotBeEmpty(),
            timeout: TimeSpan.FromSeconds(10));
        primarySelect.MouseDown();
        renderer.WaitForAssertion(
            () => renderer.FindAll(".mud-list-item").Should().BeEmpty(),
            timeout: TimeSpan.FromSeconds(10));

        // bUnit registers Blazor events under their on-form name; TriggerEvent("focusout")
        // resolves to "blazor:focusout" and matches nothing. FocusOut() dispatches the
        // correctly-named "onfocusout" event, which bubbles to MudSelect's outer div
        // (@onfocusout) and forwards to OnBlur only once the menu is closed.
        primarySelect.FocusOut();
    }

    private static void ClickSaveForm(Bunit.IRenderedComponent<Bunit.Rendering.ContainerFragment> renderer)
    {
        IElement saveButton = null;
        renderer.WaitForAssertion(() =>
        {
            saveButton = renderer.FindAll("button")
                .First(button => button.TextContent.Contains("Guardar formulario"));
        }, timeout: TimeSpan.FromSeconds(10));
        saveButton.Click();
    }

    // The Save button is Disabled="@(!success)", where success mirrors MudForm.IsValid.
    // That enabled-state render lags the field/uniqueness renders, so under full-suite
    // load the button can still be disabled when the click lands: clicking a disabled
    // MudButton is a silent no-op, the submit POST never fires, and the downstream
    // WaitForAssertion burns its whole timeout. Tests that expect a real submit must
    // gate on this explicit precondition instead of incidental timing.
    private static void WaitForSaveFormEnabled(Bunit.IRenderedComponent<Bunit.Rendering.ContainerFragment> renderer)
        => renderer.WaitForAssertion(
            () => renderer.FindAll("button")
                .First(button => button.TextContent.Contains("Guardar formulario"))
                .HasAttribute("disabled").Should().BeFalse(),
            timeout: TimeSpan.FromSeconds(15));

    private void ConfigureCatalogResponses()
    {
        MockHttp.When(HttpMethod.Get, "/ExerciseTypes")
            .Respond("application/json", """
                [
                    {
                      "id": 1,
                      "name": "Sit Up",
                      "description": "Base sit-up pattern",
                      "imageRoute": "https://cdn.example.test/sit-up.jpg",
                      "muscleAssignments": [
                        { "muscleId": 11, "role": "Primary", "sortOrder": 1 },
                        { "muscleId": 14, "role": "Secondary", "sortOrder": 1 }
                      ],
                      "isFavourite": true,
                      "parentExerciseTypeId": null,
                      "tags": [
                        { "name": "bodyweight", "category": "equipment" },
                        { "name": "rotation", "category": "mechanic" },
                        { "name": "core", "category": "type" }
                      ]
                    },
                    {
                      "id": 2,
                      "name": "Romanian Sit Up",
                      "description": "Variation with different emphasis",
                      "imageRoute": "https://cdn.example.test/romanian-sit-up.jpg",
                      "muscleAssignments": [
                        { "muscleId": 14, "role": "Primary", "sortOrder": 1 },
                        { "muscleId": 11, "role": "Secondary", "sortOrder": 1 }
                      ],
                      "isFavourite": false,
                      "parentExerciseTypeId": 1,
                      "tags": [
                        { "name": "bodyweight", "category": "equipment" },
                        { "name": "variation", "category": "type" }
                      ]
                    }
                ]
            """);
        MockHttp.When("/api/muscles")
            .Respond("application/json", """
                [
                    { "id": 11, "slug": "abs", "name": "Abs", "side": "front", "muscleGroup": "Core", "sortOrder": 110 },
                    { "id": 14, "slug": "hip-flexors", "name": "Hip flexors", "side": "front", "muscleGroup": "Legs", "sortOrder": 140 }
                ]
            """);
    }
}
