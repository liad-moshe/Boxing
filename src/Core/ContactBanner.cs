namespace Boxing.Core;

/// <summary>
/// The "Contact: Jab" / "Contact: Cross" text and how long it stays. Counts whole ticks: a contact shown on
/// tick T stays visible through tick T + duration - 1. A newer contact replaces the text and restarts the timer.
/// Call <see cref="Tick"/> once per simulation tick, before <see cref="Show"/> for that tick's contact.
/// </summary>
public sealed class ContactBanner
{
    private readonly int _duration;
    private int _remaining;
    private string _text = string.Empty;

    public ContactBanner(int durationTicks)
    {
        _duration = durationTicks;
    }

    public bool IsVisible => _remaining > 0;

    public string Text => IsVisible ? _text : string.Empty;

    /// <summary>The punch's display name ("Jab", "Lead Hook", ...), as in "Contact: Jab".</summary>
    public static string Name(ContactKind kind) => kind switch
    {
        ContactKind.Jab => "Jab",
        ContactKind.LeadHook => "Lead Hook",
        ContactKind.RearHook => "Rear Hook",
        ContactKind.LeadUppercut => "Lead Uppercut",
        ContactKind.RearUppercut => "Rear Uppercut",
        _ => "Cross",
    };

    /// <summary>Shows "&lt;label&gt;: &lt;punch&gt;" ("Contact: Jab" by default; "Blocked: Jab" for a stopped punch).</summary>
    public void Show(ContactKind kind, string label = "Contact")
    {
        if (kind == ContactKind.None)
        {
            return;
        }

        ShowText($"{label}: {Name(kind)}");
    }

    /// <summary>Shows any text for the configured ticks (the "Combo: ..." label of issue #27 reuses this class); a newer text replaces it and restarts the timer.</summary>
    public void ShowText(string text)
    {
        _text = text;
        _remaining = _duration;
    }

    public void Tick()
    {
        if (_remaining > 0)
        {
            _remaining--;
        }
    }
}
