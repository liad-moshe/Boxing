using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// The ring and fight scene. Builds a primitive ring floor, a side-on camera and a light entirely from
/// code (no external assets), runs a <see cref="RoundClock"/> from Boxing.Core, hosts the playable fight
/// (<see cref="FightController"/>) and returns to the menu on ui_back.
/// </summary>
public partial class Main : Node3D
{
    public const double RoundSeconds = 180;

    private static readonly StringName BackAction = "ui_back";

    private bool _leaving;

    /// <summary>The round clock from Boxing.Core; proves the game assembly references pure logic.</summary>
    public RoundClock Clock { get; } = new(RoundSeconds);

    public override void _Ready()
    {
        // The floor size comes from the camera data (ring.halfWidthM / halfDepthM), so the camera maths and the scene cannot drift apart.
        var cameraTuning = GameSession.Camera;
        var ringFloor = new MeshInstance3D
        {
            Name = "RingFloor",
            Mesh = new BoxMesh
            {
                Size = new Vector3((float)(2 * cameraTuning.Ring.HalfWidthM), 0.2f, (float)(2 * cameraTuning.Ring.HalfDepthM)),
                Material = new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.74f, 0.66f) },
            },
            Position = new Vector3(0f, -0.1f, 0f),
        };
        AddChild(ringFloor);

        var light = new DirectionalLight3D
        {
            Name = "Sun",
            RotationDegrees = new Vector3(-50f, -30f, 0f),
            ShadowEnabled = true,
        };
        AddChild(light);

        // Picks come from character select; a direct launch (smoke test) falls back to the first roster entry.
        var roster = GameSession.Roster;
        var player = roster.FindOrFirst(GameSession.PlayerId);
        var opponent = roster.FindOrFirst(GameSession.OpponentId);
        var moves = GameSession.Moves;
        var playerStance = GameSession.PlayerStance ?? moves.DefaultStance;
        var opponentStance = GameSession.OpponentStance ?? moves.DefaultStance;
        AddChild(FighterBuilder.Build("PlayerFighter", player, roster, $"YOU ({StanceRules.DisplayName(playerStance)})", 1f, playerStance));
        AddChild(FighterBuilder.Build("OpponentFighter", opponent, roster, $"CPU ({StanceRules.DisplayName(opponentStance)})", -1f, opponentStance));
        var playerRoot = GetNode<Node3D>("PlayerFighter");
        playerRoot.Position = new Vector3((float)roster.PlayerX, 0f, 0f);
        GetNode<Node3D>("OpponentFighter").Position = new Vector3((float)roster.OpponentX, 0f, 0f);

        // The opponent bounces (footwork animation), shows the hit reaction of a landed punch (issue #21) and, with the AI on, walks and punches (issue #35).
        var footwork = GameSession.Footwork;
        var hitReaction = GameSession.HitReaction;
        var opponentController = new OpponentController { Name = "OpponentFootwork" };
        opponentController.Setup(GetNode<Node3D>("OpponentFighter"), opponent, roster, moves, footwork, opponentStance, hitReaction);

        // The bout ticks both fighters (issue #35): with the AI switch on the opponent walks and punches, off it stands as before. A new ring is a new bout and brain.
        var ai = AiSwitch.Enabled ? GameSession.Ai : null;
        var bout = new Bout(moves, roster.PlayerX, roster.OpponentX, ai, ai is null ? null : new SeededRandom(AiSwitch.Seed ?? (int)Time.GetTicksUsec()), (move, _) => opponentController.HeadReachLimit(move));

        // The ring is the fight: the player's boxer is controllable from the first physics tick.
        var fight = new FightController { Name = "Fight" };
        fight.Setup(playerRoot, player, roster, moves, playerStance, footwork, opponent, hitReaction, opponentController, bout, GameSession.Ai.CpuTextFrames);
        opponentController.Bind(bout, player, hitReaction, fight);
        AddChild(fight);

        // Side-on camera, like a classic fighting game (client decision, docs/vision.md): opens on the whole ring, dollies in, then follows the player.
        var camera = new FightCamera { Name = "Camera" };
        camera.Setup(cameraTuning, playerRoot, GetNode<Node3D>("OpponentFighter"), fight);
        AddChild(camera);

        opponentController.Watch(fight);
        AddChild(opponentController);
    }

    public override void _Process(double delta)
    {
        Clock.Tick(delta);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // IsActionPressed ignores key echo by default, so a held Escape fires once.
        if (_leaving || !@event.IsActionPressed(BackAction))
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        _leaving = true;
        // From the ring ScreenFlow only ever answers GoToMenu (Escape never quits from here).
        if (ScreenFlow.OnBack(Screen.Ring) == BackResult.GoToMenu)
        {
            GameSession.Clear();
            GetTree().ChangeSceneToFile(ScenePaths.Menu);
        }
    }
}
