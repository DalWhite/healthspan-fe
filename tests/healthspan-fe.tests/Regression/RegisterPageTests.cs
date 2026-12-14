using Bunit;
using Bunit.TestDoubles;
using FluentAssertions;
using Healthspan.Authentication;
using Healthspan.Authentication.Models;
using healthspan_fe.tests.Infrastructure;
using healthspan_fe_wasm_pwa.Components.Identity;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace healthspan_fe.tests.Regression;

public class RegisterPageTests : BlazorTestBase
{
    private IAccountManagement StubSuccessfulRegistration()
    {
        var account = Substitute.For<IAccountManagement>();
        account.RegisterAsync("new@healthspan.dev", "correct-horse")
            .Returns(new FormResult { Succeeded = true });
        Services.AddSingleton(account);
        return account;
    }

    private IAccountManagement StubClosedRegistration()
    {
        var account = Substitute.For<IAccountManagement>();
        account.RegisterAsync("new@healthspan.dev", "correct-horse")
            .Returns(new FormResult
            {
                Succeeded = false,
                Code = "registration_closed",
                ErrorList = ["Registration is closed on this instance."],
            });
        Services.AddSingleton(account);
        return account;
    }

    private IRenderedComponent<Register> RegisterWithReturnUrl(string? returnUrl)
    {
        AuthContext.SetNotAuthorized();
        var navigationManager = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        if (returnUrl is not null)
        {
            navigationManager.NavigateTo(
                navigationManager.GetUriWithQueryParameter("returnUrl", returnUrl));
        }

        return Render<Register>();
    }

    [Fact]
    public void Register_Success_From_Deep_Link_Offers_The_Original_Destination()
    {
        // D3 (unauth-redirect-state.md): registering from a shared link must
        // pay the user back with the destination they came for.
        StubSuccessfulRegistration();
        var cut = RegisterWithReturnUrl("/training/history");

        var inputs = cut.FindAll("input");
        inputs[0].Change("new@healthspan.dev");
        inputs[1].Change("correct-horse");
        inputs[2].Change("correct-horse");

        cut.Find("button:contains('Crear cuenta')").Click();

        cut.WaitForAssertion(() =>
        {
            cut.Markup.Should().Contain(
                "Cuenta creada. Inicia sesión para volver a tu historial de entrenamientos.");
        });
    }

    [Fact]
    public void Register_Success_Cta_Returns_To_Login_With_ReturnUrl()
    {
        StubSuccessfulRegistration();
        var navigationManager = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        var cut = RegisterWithReturnUrl("/training/history");

        var inputs = cut.FindAll("input");
        inputs[0].Change("new@healthspan.dev");
        inputs[1].Change("correct-horse");
        inputs[2].Change("correct-horse");

        cut.Find("button:contains('Crear cuenta')").Click();

        cut.WaitForAssertion(() =>
            cut.Find("button:contains('Iniciar sesión y volver')").Should().NotBeNull());

        // ≤2 taps back to the original destination.
        cut.Find("button:contains('Iniciar sesión y volver')").Click();

        navigationManager.Uri.Should()
            .EndWith("/login?returnUrl=%2Ftraining%2Fhistory");
    }

    [Fact]
    public void Register_Rejects_Unsafe_ReturnUrl_In_Success_Panel()
    {
        StubSuccessfulRegistration();
        var cut = RegisterWithReturnUrl("//malicious.example");

        var inputs = cut.FindAll("input");
        inputs[0].Change("new@healthspan.dev");
        inputs[1].Change("correct-horse");
        inputs[2].Change("correct-horse");

        cut.Find("button:contains('Crear cuenta')").Click();

        cut.WaitForAssertion(() =>
        {
            // Same validation contract as login: no contextual CTA for an
            // external returnUrl — the generic success copy is shown instead.
            cut.Markup.Should().NotContain("Iniciar sesión y volver");
            cut.Markup.Should().Contain("Te has registrado correctamente.");
        });
    }

    [Fact]
    public void Register_Closed_Beta_Explains_The_Invite_Only_Gate_Instead_Of_Raw_Error()
    {
        // t_827f1857 / ux-audit §4.3: the API answers 403 registration_closed
        // for non-allowlisted emails. The user must get a comprehension panel
        // with a way out — not the raw API copy, not a swallowed generic error.
        StubClosedRegistration();
        var navigationManager = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        var cut = RegisterWithReturnUrl(null);

        // The gate is explained before the user even submits.
        cut.Markup.Should().Contain("Beta cerrada: el acceso es por invitación.");

        var inputs = cut.FindAll("input");
        inputs[0].Change("new@healthspan.dev");
        inputs[1].Change("correct-horse");
        inputs[2].Change("correct-horse");

        cut.Find("button:contains('Crear cuenta')").Click();

        cut.WaitForAssertion(() =>
        {
            cut.Markup.Should().Contain("Healthspan está en beta con acceso por invitación");
            cut.Markup.Should().Contain("Solo los emails pre-aprobados pueden crear una cuenta");
            cut.Find("a[href^='mailto:']").Should().NotBeNull();
            // The form is replaced by the panel — no dead-end.
            cut.FindAll("input").Should().BeEmpty();
            // No raw API copy, no swallowed generic error.
            cut.Markup.Should().NotContain("Registration is closed");
            cut.Markup.Should().NotContain("An unknown error");
        });

        // Way out: the panel CTA returns to login (with the safe default returnUrl).
        cut.Find("button:contains('Volver a iniciar sesión')").Click();
        navigationManager.Uri.Should().EndWith("/login?returnUrl=%2Ftraining%2Ftoday");
    }

    [Fact]
    public void Register_Without_ReturnUrl_Keeps_The_Generic_Success_Copy()
    {
        StubSuccessfulRegistration();
        var cut = RegisterWithReturnUrl(null);

        var inputs = cut.FindAll("input");
        inputs[0].Change("new@healthspan.dev");
        inputs[1].Change("correct-horse");
        inputs[2].Change("correct-horse");

        cut.Find("button:contains('Crear cuenta')").Click();

        cut.WaitForAssertion(() =>
        {
            cut.Markup.Should().Contain("Te has registrado correctamente.");
            cut.Markup.Should().NotContain("Vista protegida");
        });
    }
}
