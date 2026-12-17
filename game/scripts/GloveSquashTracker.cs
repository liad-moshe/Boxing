using Boxing.Core;

namespace Boxing.Game;

/// <summary>
/// The punching glove's squash after a landed punch (issue #21 look, shared by the player's and the CPU's adapters): <see cref="Start"/> on the contact tick,
/// then <see cref="Step"/> once per tick gives the glove's scale until the attack, hold and return frames are over.
/// </summary>
public sealed class GloveSquashTracker
{
    private readonly ContactTuning _contact;
    private int _ticks = -1;
    private BodySide _side;

    public GloveSquashTracker(ContactTuning contact)
    {
        _contact = contact;
    }

    /// <summary>Starts (or restarts) the squash of this glove on this tick.</summary>
    public void Start(BodySide side)
    {
        _ticks = 0;
        _side = side;
    }

    /// <summary>Ends any squash (the look is off).</summary>
    public void Stop() => _ticks = -1;

    /// <summary>The squash of this tick, or null when none is running; advances one tick.</summary>
    public GloveSquashState? Step()
    {
        if (_ticks < 0)
        {
            return null;
        }

        var total = _contact.SquashAttackFrames + _contact.SquashHoldFrames + _contact.SquashReturnFrames;
        var state = new GloveSquashState(_side, GloveSquash.Scale(_contact, _ticks));
        _ticks = _ticks + 1 >= total ? -1 : _ticks + 1;
        return state;
    }
}
