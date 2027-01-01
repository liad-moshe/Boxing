namespace Boxing.Core;

/// <summary>The main menu items, top to bottom. The value is the item's index in the <see cref="MenuSelection"/>.</summary>
public enum MainMenuItem
{
    NewGame,
    Licenses,
    Exit,
}

/// <summary>Which item the main menu starts on. A screen asks for its item before going back; the menu takes that choice once.</summary>
public sealed class MenuStart
{
    private MainMenuItem _next = MainMenuItem.NewGame;

    public void ReturnTo(MainMenuItem item) => _next = item;

    /// <summary>The start index of the menu that is appearing now; a later menu starts on New Game again.</summary>
    public int Take()
    {
        var index = (int)_next;
        _next = MainMenuItem.NewGame;
        return index;
    }
}
