using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// The impact puff of a landed punch (issue #22, extra X1): one low-poly sphere and thin boxes in one flat unshaded colour, drawn without a depth test, built in
/// code (no asset). It sits at a world point, scales by the Core curve on each physics tick (n = 1 on the contact tick) and frees itself on the tick after its
/// lifetime. The tick count comes from the engine's physics frame counter, so it does not matter whether the node's own first tick is the tick it was spawned.
/// </summary>
public partial class ImpactPuffNode : Node3D
{
    public const string NodeName = "ImpactPuff";

    private PuffSize _size = null!;
    private ulong _spawnFrame;

    /// <summary>Ticks since the contact tick, 1 on the contact tick (smoke and tests).</summary>
    public int Tick { get; private set; }

    /// <summary>Sphere radius at full size, in metres.</summary>
    public float CoreRadius { get; private set; }

    /// <summary>Ray length at full size, in metres.</summary>
    public float RayLength { get; private set; }

    /// <summary>Builds the meshes. Call before adding the node to the tree, then set its world position after.</summary>
    public void Setup(PuffTuning tuning, ContactKind kind, float gloveRadius)
    {
        Name = NodeName;
        _size = tuning.Size(kind);
        CoreRadius = (float)_size.CoreRadiusGloveShare * gloveRadius;
        RayLength = (float)_size.RayLengthGloveShare * gloveRadius;
        var (r, g, b) = FighterRoster.ParseHexColor(tuning.Color);
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color((float)r, (float)g, (float)b),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            NoDepthTest = true,
        };

        AddChild(Piece("Core", new SphereMesh { Radius = CoreRadius, Height = 2f * CoreRadius, RadialSegments = 8, Rings = 4, Material = material }, Vector3.Zero, Basis.Identity));
        var thickness = (float)tuning.RayThicknessGloveShare * gloveRadius;
        var rayIndex = 0;
        foreach (var d in ImpactPuff.RayDirections(tuning.RayCount))
        {
            // Each ray starts at the sphere's surface and points outward along its direction (the box's long axis is its Y).
            var dir = new Vector3((float)d.X, (float)d.Y, (float)d.Z);
            AddChild(Piece($"Ray{rayIndex++}", new BoxMesh { Size = new Vector3(thickness, RayLength, thickness), Material = material }, dir * (CoreRadius + (RayLength * 0.5f)), FighterBuilder.Orient(dir)));
        }

        _spawnFrame = Engine.GetPhysicsFrames();
        Pose();
    }

    public override void _PhysicsProcess(double delta)
    {
        Pose();
    }

    private static MeshInstance3D Piece(string name, Mesh mesh, Vector3 position, Basis basis) => new()
    {
        Name = name,
        Mesh = mesh,
        Transform = new Transform3D(basis, position),
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    private void Pose()
    {
        Tick = (int)(Engine.GetPhysicsFrames() - _spawnFrame) + 1;
        if (ImpactPuff.IsDone(_size, Tick))
        {
            QueueFree();
            return;
        }

        // A zero scale makes a singular transform, so the puff is hidden on its last tick instead (the curve is exactly 0 there).
        var s = (float)ImpactPuff.Scale(_size, Tick);
        Visible = s > 0f;
        Scale = Vector3.One * Mathf.Max(s, 1e-5f);
    }
}
