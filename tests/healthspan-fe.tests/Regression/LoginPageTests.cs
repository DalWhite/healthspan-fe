using Bunit;
using Bunit.TestDoubles;
using FluentAssertions;
using Healthspan.Authentication;
using Healthspan.Authentication.Models;
using healthspan_fe.tests.Infrastructure;
using healthspan_fe_wasm_pwa.Components.Identity;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using Xunit;

namespace healthspan_fe.tests.Regression;

public class LoginPageTests : BlazorTestBase
{
    [Fact]
    public void Login_Renders_A_Single_Visible_Page_Heading()
    {
        var account = Substitute.For<IAccountManagement>();
        Services.AddSingleton(account);

        var cut = Render<Login>();

        var headings = cut.FindAll("h1");
        headings.Should().ContainSingle();
        headings[0].TextContent.Should().Be("Iniciar sesión");
    }

    [Fact]
    public async Task Google_Login_Navigates_To_Requested_Local_ReturnUrl()
    {
        var account = Substitute.For<IAccountManagement>();
        account.LoginWithGoogleAsync("google-credential")
            .Returns(new FormResult { Succeeded = true });
        Services.AddSingleton(account);

        var navigationManager = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        navigationManager.NavigateTo(
            navigationManager.GetUriWithQueryParameter("returnUrl", "/training/history"));
        var cut = Render<Login>();

        await cut.InvokeAsync(() => cut.Instance.HandleGoogleCredentialAsync("google-credential"));

        navigationManager.Uri.Should().EndWith("/training/history");
    }

    [Theory]
    [InlineData("https://malicious.example")]
    [InlineData("//malicious.example")]
    public async Task Google_Login_Rejects_NonLocal_ReturnUrl(string returnUrl)
    {
        var account = Substitute.For<IAccountManagement>();
        account.LoginWithGoogleAsync("google-credential")
            .Returns(new FormResult { Succeeded = true });
        Services.AddSingleton(account);

        var navigationManager = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        navigationManager.NavigateTo(
            navigationManager.GetUriWithQueryParameter("returnUrl", returnUrl));
        var cut = Render<Login>();

        await cut.InvokeAsync(() => cut.Instance.HandleGoogleCredentialAsync("google-credential"));

        navigationManager.Uri.Should().EndWith("/training/today");
    }

    [Fact]
    public void Invalid_Email_Shows_The_Error_On_The_Field_And_Keeps_What_The_User_Typed()
    {
        var account = Substitute.For<IAccountManagement>();
        Services.AddSingleton(account);

        var cut = Render<Login>();
        cut.FindAll("input")[0].Change("not-an-email");

        cut.WaitForAssertion(() =>
        {
            // NN/g: the message sits next to the field, names the fix, and the
            // typed value is never thrown away.
            cut.Markup.Should().Contain("Usa un correo electrónico como nombre@ejemplo.com.");
            cut.FindComponents<MudTextField<string>>()[0].Instance.Value
                .Should().Be("not-an-email");
            // A field problem must not escalate into a generic form-wide banner.
            cut.FindAll(".hs-login-formerror").Should().BeEmpty();
            account.DidNotReceive().LoginAsync(Arg.Any<string>(), Arg.Any<string>());
        });
    }

    [Theory]
    // Parity with the old ^[^@\s]+@[^@\s]+\.[^@\s]+$ pattern, now segment-based.
    [InlineData("wall@healthspan.dev", false)]
    [InlineData("a@b.c", false)]
    [InlineData("a@b.co.uk", false)]
    [InlineData("not-an-email", true)]
    [InlineData("a@b", true)]
    [InlineData("@b.co", true)]
    [InlineData("a@", true)]
    [InlineData("a@@b.co", true)]
    [InlineData("a@.co", true)]
    [InlineData("a@b.", true)]
    [InlineData("a b@c.com", true)]
    public void Email_Rule_Rejects_Malformed_And_Accepts_Well_Formed_Addresses(
        string email, bool mustReject)
    {
        var account = Substitute.For<IAccountManagement>();
        Services.AddSingleton(account);

        var cut = Render<Login>();
        cut.FindAll("input")[0].Change(email);

        cut.WaitForAssertion(() =>
            cut.Markup.Contains("Usa un correo electrónico como nombre@ejemplo.com.")
                .Should().Be(mustReject));
    }

    [Theory]
    [InlineData("Invalid login attempt.",
        "Ese correo y contraseña no coinciden. Revísalos e inténtalo de nuevo.")]
    [InlineData("This account is temporarily locked.",
        "Demasiados intentos. Espera unos minutos e inténtalo de nuevo.")]
    public void Failed_Sign_In_Restates_The_Server_Error_In_Plain_Language(
        string serverError, string expectedMessage)
    {
        var account = Substitute.For<IAccountManagement>();
        account.LoginAsync("wall@healthspan.dev", "wrong-password")
            .Returns(new FormResult { Succeeded = false, ErrorList = [serverError] });
        Services.AddSingleton(account);

        var cut = Render<Login>();
        var inputs = cut.FindAll("input");
        inputs[0].Change("wall@healthspan.dev");
        inputs[1].Change("wrong-password");

        // Through the button, the way a user does it, so the failure lands in
        // the rendered form and not just in the service call.
        cut.Find("button:contains('Iniciar sesión')").Click();

        cut.WaitForAssertion(() =>
        {
            var banner = cut.Find(".hs-login-formerror");
            banner.TextContent.Should().Contain(expectedMessage);
            banner.GetAttribute("role").Should().Be("alert");
            cut.FindComponents<MudTextField<string>>()[0].Instance.Value
                .Should().Be("wall@healthspan.dev",
                    "a failed sign-in never erases what the user typed");
        });
    }

    [Fact]
    public void Login_Fields_Have_Visible_Labels_That_Never_Disappear_When_Typing()
    {
        var account = Substitute.For<IAccountManagement>();
        Services.AddSingleton(account);

        var cut = Render<Login>();

        // Forms rule (DESIGN.md §5): labels above fields, never placeholder-as-label.
        // Field identity must not depend on placeholder text that vanishes on typing.
        var labels = cut.FindAll(".mud-input-label");
        labels.Select(l => l.TextContent.Trim())
            .Should().Contain(["Correo electrónico", "Contraseña"]);

        foreach (var input in cut.FindAll("input"))
        {
            string.IsNullOrWhiteSpace(input.GetAttribute("placeholder")).Should()
                .BeTrue("no login field may use a placeholder as its label");
        }

        // NN/g: when the user types, the field floats its label to the outline
        // notch and it stays visible — the identity never disappears
        // (the t_2e7e6867 regression). MudBlazor 6.21 drives this with the
        // mud-shrink class on the input root (value) + :focus-within (focus).
        var inputs = cut.FindAll("input");
        inputs[0].Change("wall@example.com");
        inputs[1].Change("correct-horse");

        cut.WaitForAssertion(() =>
        {
            cut.FindAll(".mud-input.mud-shrink").Should().HaveCount(2);
        }, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Email_Login_Lands_Back_In_Origin_Context()
    {
        var account = Substitute.For<IAccountManagement>();
        account.LoginAsync("test@healthspan.dev", "correct-horse")
            .Returns(new FormResult { Succeeded = true });
        Services.AddSingleton(account);

        var navigationManager = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        navigationManager.NavigateTo(
            navigationManager.GetUriWithQueryParameter("returnUrl", "/training/today"));
        var cut = Render<Login>();

        var inputs = cut.FindAll("input");
        inputs[0].Change("test@healthspan.dev");
        inputs[1].Change("correct-horse");

        await cut.InvokeAsync(() => cut.Instance.DoLoginAsync());

        navigationManager.Uri.Should().EndWith("/training/today");
    }

    [Fact]
    public void Login_With_ReturnUrl_Is_Contextual_And_Login_First()
    {
        // D2 (unauth-redirect-state.md): a surviving returnUrl turns the
        // anonymous login into the continuation of a started task.
        var account = Substitute.For<IAccountManagement>();
        Services.AddSingleton(account);

        var navigationManager = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        navigationManager.NavigateTo(
            navigationManager.GetUriWithQueryParameter("returnUrl", "/training/today"));
        var cut = Render<Login>();

        cut.FindAll(".hs-chip-protected").Should().ContainSingle();
        cut.Markup.Should().Contain("Vista protegida · Entrenamiento de hoy");
        cut.Find("h1").TextContent.Should().Be("Continúa donde lo dejaste");
        cut.Markup.Should().Contain("Al entrar vuelves directamente a tu entrenamiento de hoy");

        // Login-first: the Google CTA is the primary filled button that comes
        // before the email form in the DOM; the email form is the alternative
        // under the separator.
        var buttonTexts = cut.FindAll("button")
            .Select(b => b.TextContent.Trim())
            .ToList();
        var google = cut.Find("button.hs-google-primary");
        var email = cut.Find("button:contains('Entrar con email')");
        google.ClassList.Should().Contain("mud-button-filled");
        google.TextContent.Should().Contain("Continuar con Google");
        email.ClassList.Should().Contain("mud-button-filled");
        buttonTexts.IndexOf("Continuar con Google")
            .Should().BeLessThan(buttonTexts.IndexOf("Entrar con email"));
        cut.Markup.Should().Contain("o con tu email");
        cut.Markup.Should().Contain("¿No tienes cuenta?");
    }

    [Fact]
    public void Login_Contextual_Register_Link_Preserves_ReturnUrl()
    {
        // D3: the funnel to a new account keeps the destination alive.
        var account = Substitute.For<IAccountManagement>();
        Services.AddSingleton(account);

        var navigationManager = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        navigationManager.NavigateTo(
            navigationManager.GetUriWithQueryParameter("returnUrl", "/health/biomarkers"));
        var cut = Render<Login>();

        cut.Find("button:contains('Crear cuenta gratis')").Click();

        navigationManager.Uri.Should()
            .EndWith("/register?returnUrl=%2Fhealth%2Fbiomarkers");
    }

    [Fact]
    public void Login_With_Expired_Flag_Shows_The_Session_Copy()
    {
        // D5: a dead session is named as such, not treated as a cold link.
        var account = Substitute.For<IAccountManagement>();
        Services.AddSingleton(account);

        var navigationManager = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        navigationManager.NavigateTo(
            navigationManager.GetUriWithQueryParameter("returnUrl", "/settings"));
        navigationManager.NavigateTo(
            navigationManager.GetUriWithQueryParameter("expired", "1"));
        var cut = Render<Login>();

        cut.Markup.Should().Contain("Tu sesión caducó. Inicia sesión para continuar donde lo dejaste.");
    }

    [Fact]
    public void Login_Without_ReturnUrl_Keeps_The_Generic_Login()
    {
        // The accepted behavior of /login with no context is untouched.
        var account = Substitute.For<IAccountManagement>();
        Services.AddSingleton(account);

        var cut = Render<Login>();

        cut.Find("h1").TextContent.Should().Be("Iniciar sesión");
        cut.FindAll(".hs-chip-protected").Should().BeEmpty();
        cut.Markup.Should().NotContain("Continúa donde lo dejaste");
        cut.Find("button:contains('Iniciar sesión')")
            .ClassList.Should().Contain("mud-button-filled");
        // Generic mode keeps the original order: email form first, Google as
        // the outlined alternative.
        cut.Find(".google-button").ClassList.Should().Contain("mud-button-outlined");
    }
}
