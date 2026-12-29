using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The dark is what keeps a place alive. Where the Court has taken it, trees are bare, grass is grey and lamps barely glow.
/// Giving a district its core back sends life out from the heart of it, block by block.
/// </summary>
public sealed class DistrictLife : MonoBehaviour
{
    private const float WaveSpeed = 34f;     // Metres per second.
    private const float Wake = 3.5f;         // Seconds for one block to turn.

    public static readonly CityDistrict[] Captive =
        { CityDistrict.Gardens, CityDistrict.OldTown, CityDistrict.Uptown, CityDistrict.Harbor, CityDistrict.Heights, CityDistrict.Works };

    private static readonly Color DeadGrass = new Color(0.17f, 0.155f, 0.135f);
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

    private enum Kind { Crown, DeadCrown, Grass, Glow }

    private sealed class Piece
    {
        public Renderer Renderer;
        public Kind Kind;
        public Color Living;
        public Color Light;
    }

    private sealed class BlockLife
    {
        public CityDistrict District;
        public Vector3 Center;
        public readonly List<Piece> Pieces = new List<Piece>();
        public float Life = -1f;       // 0 withered, 1 alive. -1 has never been painted.
        public float WakeAt = -1f;
    }

    private readonly List<BlockLife> blocks = new List<BlockLife>();
    private readonly Dictionary<CityDistrict, float> pulse = new Dictionary<CityDistrict, float>();
    private MaterialPropertyBlock paint;
    private MassProgression growth;
    private BlockLife open;

    public static DistrictLife Instance { get; private set; }

    /// <summary>The King holds the last three districts together.</summary>
    public static string PlaceOf(CityDistrict district)
    {
        return district == CityDistrict.Heights || district == CityDistrict.Works ? CityDistrict.Harbor.ToString() : district.ToString();
    }

    public static Vector3 HeartOf(CityDistrict district)
    {
        switch (district)
        {
            case CityDistrict.Gardens: return CityMap.ParkGreen;
            case CityDistrict.OldTown: return CityMap.OldTownCourt;
            case CityDistrict.Uptown: return CityMap.CivicSquare;
            default: return CityMap.HarborYard;
        }
    }

    /// <summary>The last lit street is always alive.</summary>
    public static bool IsAlive(CityDistrict district)
    {
        return district == CityDistrict.Core || (MassProgression.Instance != null && MassProgression.Instance.IsFreed(PlaceOf(district)));
    }

    /// <summary>How well the lamps at a point burn, 0.16 to 1.</summary>
    public float LampStrength(Vector3 at)
    {
        CityDistrict district = CityMap.DistrictAt(at);
        if (district == CityDistrict.Core) return 1f;

        float reached = !IsAlive(district) ? 0f
            : pulse.TryGetValue(district, out float started)
                ? Mathf.Clamp01((Time.time - started - (at - HeartOf(district)).magnitude / WaveSpeed) / Wake) : 1f;
        return Mathf.Lerp(0.16f, 1f, reached);
    }

    // ---------------------------------------------------------------- Called while the city is built

    public void BeginBlock(CityDistrict district, Vector3 center)
    {
        Instance = this;
        open = new BlockLife { District = district, Center = center };
        blocks.Add(open);
    }

    public void AddCrown(Renderer crown, Color color) => Add(crown, Kind.Crown, color, Color.black);
    public void AddDeadCrown(Renderer crown) => Add(crown, Kind.DeadCrown, Color.white, Color.black);
    public void AddGrass(Renderer grass, Color color) => Add(grass, Kind.Grass, color, Color.black);
    public void AddGlow(Renderer glow, Color light) => Add(glow, Kind.Glow, Color.white, light);

    private void Add(Renderer piece, Kind kind, Color living, Color light)
    {
        open.Pieces.Add(new Piece { Renderer = piece, Kind = kind, Living = living, Light = light });
    }

    // ---------------------------------------------------------------- Life

    private void Awake()
    {
        Instance = this;
        paint = new MaterialPropertyBlock();
    }

    private void Start()
    {
        growth = MassProgression.Instance;
        if (growth != null)
        {
            growth.Freed += OnFreed;
            growth.Changed += Match;
        }

        Match();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (growth == null) return;

        growth.Freed -= OnFreed;
        growth.Changed -= Match;
    }

    /// <summary>Loading a save shows the right state at once, with no wave.</summary>
    private void Match()
    {
        foreach (BlockLife block in blocks)
        {
            if (block.WakeAt >= 0f || pulse.ContainsKey(block.District) && IsAlive(block.District)) continue;

            float wanted = IsAlive(block.District) ? 1f : 0f;
            if (!Mathf.Approximately(block.Life, wanted)) Paint(block, wanted);
        }
    }

    private void OnFreed(string place)
    {
        foreach (CityDistrict district in Captive)
        {
            if (PlaceOf(district) == place) pulse[district] = Time.time;
        }

        foreach (BlockLife block in blocks)
        {
            if (PlaceOf(block.District) == place && block.Life < 1f)
            {
                block.WakeAt = Time.time + (block.Center - HeartOf(block.District)).magnitude / WaveSpeed;
            }
        }
    }

    private void Update()
    {
        foreach (BlockLife block in blocks)
        {
            if (block.WakeAt < 0f || Time.time < block.WakeAt) continue;

            float life = Mathf.Clamp01((Time.time - block.WakeAt) / Wake);
            Paint(block, life);
            if (life >= 1f) block.WakeAt = -1f;
        }
    }

    private void Paint(BlockLife block, float life)
    {
        block.Life = life;
        foreach (Piece piece in block.Pieces)
        {
            if (piece.Renderer == null) continue;

            switch (piece.Kind)
            {
                case Kind.Crown: piece.Renderer.enabled = life > 0.02f; break;
                case Kind.DeadCrown: piece.Renderer.enabled = life < 0.5f; break;
            }

            if (life >= 1f)
            {
                piece.Renderer.SetPropertyBlock(null);   // Back to the shared material, and to fast batching.
                continue;
            }

            paint.Clear();
            if (piece.Kind == Kind.Glow) paint.SetColor(Emission, piece.Light * Mathf.Lerp(0.05f, 1f, life));
            else if (piece.Kind == Kind.Grass) paint.SetColor(BaseColor, Color.Lerp(DeadGrass, piece.Living, life));
            else if (piece.Kind == Kind.Crown) paint.SetColor(BaseColor, Color.Lerp(new Color(0.2f, 0.15f, 0.1f), piece.Living, life));
            else continue;
            piece.Renderer.SetPropertyBlock(paint);
        }
    }
}
