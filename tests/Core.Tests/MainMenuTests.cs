using Xunit;

namespace Boxing.Core.Tests;

public class MainMenuTests
{
    [Fact]
    public void Items_AreNewGame_Licenses_Exit_InThatOrder()
    {
        Assert.Equal(new[] { MainMenuItem.NewGame, MainMenuItem.Licenses, MainMenuItem.Exit }, System.Enum.GetValues<MainMenuItem>());
    }

    [Fact]
    public void Start_WithNothingRemembered_IsNewGame()
    {
        Assert.Equal((int)MainMenuItem.NewGame, new MenuStart().Take());
    }

    [Fact]
    public void ReturnTo_IsUsedOnce_ThenNewGameAgain()
    {
        var start = new MenuStart();
        start.ReturnTo(MainMenuItem.Licenses);
        Assert.Equal((int)MainMenuItem.Licenses, start.Take());
        Assert.Equal((int)MainMenuItem.NewGame, start.Take());
    }
}
