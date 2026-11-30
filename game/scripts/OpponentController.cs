using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// Per-tick source for the idle opponent's footwork (issue #14). The opponent has no AI yet, so it only bounces in place: each physics
/// tick it feeds the pure footwork a free-running tick counter (started <c>idle.opponentPhaseOffsetFrames</c> ahead of the player's, so the
/// two bounces are not in lockstep) and poses the opponent. It changes nothing about the fight.
/// </summary>
public partial class OpponentController : Node
{
    private FighterFootwork _footwork = null!;
    private FighterAnimator _animator = null!;
    private int _tick;
    private int _offset;
    private bool _footworkShown;

    /// <summary>The tick number the bounce used on the last physics tick, including the phase offset (smoke and tests).</summary>
    public int LastFootworkTick { get; private set; }

    /// <summary>Call before adding the node to the tree.</summary>
    public void Setup(Node3D root, FighterDef opponent, FighterRoster roster, MoveSet moves, FootworkTuning footwork, Stance stance)
    {
        _footwork = new FighterFootwork(root, opponent, roster, moves, footwork, stance, -1f);
        _animator = new FighterAnimator(root, opponent, roster, moves, -1f, stance);
        _offset = footwork.Idle.OpponentPhaseOffsetFrames;
    }

    public override void _PhysicsProcess(double delta)
    {
        LastFootworkTick = _tick + _offset;
        if (FootworkSwitch.Enabled)
        {
            var offset = _footwork.Tick(0.0, default, LastFootworkTick);
            _footworkShown = true;
            _animator.Apply(default, offset, _footwork.Lean);
        }
        else if (_footworkShown)
        {
            _footwork.Restore();
            _animator.Apply(default);
            _footworkShown = false;
        }

        _tick++;
    }
}
