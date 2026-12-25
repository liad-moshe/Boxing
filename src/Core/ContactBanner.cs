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

    /// <summary>The player's punch: "Contact: Jab" when it landed, "Blocked: Jab" or "Slipped: Jab" when the CPU defended it (issue #35 step 2).</summary>
    public void Show(ContactKind kind, HitOutcome outcome = HitOutcome.Landed)
    {
        if (kind != ContactKind.None)
        {
            var prefix = outcome switch
            {
                HitOutcome.Blocked => "Blocked",
                HitOutcome.Slipped => "Slipped",
                _ => "Contact",
            };
            ShowText($"{prefix}: {PunchName(kind)}");
        }
    }

    /// <summary>A CPU punch (issue #35): "Hit by CPU: Jab" when it landed, "You blocked: Jab" or "You slipped: Jab" when the player defended it.</summary>
    public void ShowHitTaken(ContactKind kind, HitOutcome outcome = HitOutcome.Landed)
    {
        if (kind != ContactKind.None)
        {
            var prefix = outcome switch
            {
                HitOutcome.Blocked => "You blocked",
                HitOutcome.Slipped => "You slipped",
                _ => "Hit by CPU",
            };
            ShowText($"{prefix}: {PunchName(kind)}");
        }
    }

    /// <summary>Slice F4 R5: "Counter!" for a Counter by the player, "CPU Counter!" for one by the CPU.</summary>
    public void ShowCounter(bool byPlayer) => ShowText(byPlayer ? "Counter!" : "CPU Counter!");

    private static string PunchName(ContactKind kind) => kind switch
    {
        ContactKind.Jab => "Jab",
        ContactKind.LeadHook => "Lead Hook",
        ContactKind.RearHook => "Rear Hook",
        ContactKind.LeadUppercut => "Lead Uppercut",
        ContactKind.RearUppercut => "Rear Uppercut",
        _ => "Cross",
    };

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
