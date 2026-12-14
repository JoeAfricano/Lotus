using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace Lotus.UITests;

/// <summary>
/// Modo Lotus (big screen) opens, walks to Descobrir (the store page, 84 errors on 09/12/2026) and closes again.
/// Only tab keys (PageDown) and F11 are pressed: never Enter or Space, which could start a game.
/// </summary>
[Collection(LotusAppCollection.Name)]
public sealed class BigScreenTests(LotusAppFixture lotus)
{
    [UiFact]
    public void Big_screen_opens_the_store_page_and_closes()
    {
        lotus.OpenSection("home");
        var button = lotus.Window.FindFirstDescendant(cf => cf.ByAutomationId("title-big-screen"));
        Assert.True(button is not null, "The Modo Lotus button (title-big-screen) is missing.");
        button.Patterns.Invoke.Pattern.Invoke();
        Thread.Sleep(3000); // entrance animation and library art

        // The big screen draws its own controls (not exposed to UI Automation): Lotus's log says it opened.
        Assert.True(lotus.Logged("Big screen opened"), "Modo Lotus did not open.");
        lotus.Window.SetForeground();
        Keyboard.Type(VirtualKeyShort.NEXT); Thread.Sleep(1200); // Início -> Biblioteca
        Keyboard.Type(VirtualKeyShort.NEXT); Thread.Sleep(5000); // -> Descobrir: the store chart loads
        lotus.Screenshot("10-big-screen-discover");

        Assert.True(lotus.IsRunning, "Lotus closed on the Modo Lotus store page.");
        var errors = lotus.ScreenErrorsInLog();
        Assert.True(errors.Count == 0, $"Lotus logged a screen error on the Modo Lotus store page:\n{string.Join("\n", errors)}");

        Keyboard.Type(VirtualKeyShort.F11); Thread.Sleep(2500); // leave Modo Lotus
        Assert.True(lotus.Logged("Big screen closed"), "Modo Lotus did not close with F11.");
        Assert.True(lotus.Window.FindFirstDescendant(cf => cf.ByAutomationId("nav-home")) is not null, "The side menu did not come back after Modo Lotus.");
    }
}
