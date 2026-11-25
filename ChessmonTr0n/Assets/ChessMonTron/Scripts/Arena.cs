using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The chessboard arena. Holds the board bounds, every registered cycle,
/// and the geometry queries used for collisions and AI.
/// Place it at the centre of the board, unrotated, scale 1.
/// </summary>
public class Arena : MonoBehaviour
{
    static Arena instance;
    public static Arena Instance
    {
        get
        {
            if (!instance) instance = FindFirstObjectByType<Arena>();
            return instance;
        }
    }

    [Header("Board")]
    [Tooltip("8 for a chessboard.")]
    public int squaresPerSide = 8;
    [Tooltip("World units per square. 10 gives an 80 x 80 arena.")]
    public float squareSize = 10f;

    [Header("Board visuals (optional)")]
    public Material lightSquare;
    public Material darkSquare;
    public bool buildBoardOnPlay = true;

    readonly List<LightCycle> cycles = new List<LightCycle>();
    public IReadOnlyList<LightCycle> Cycles => cycles;

    public float HalfSize => squaresPerSide * squareSize * 0.5f;
    public Vector2 Center2D => new Vector2(transform.position.x, transform.position.z);
    Vector2 Center => Center2D;

    void Awake()
    {
        instance = this;
        if (buildBoardOnPlay && transform.Find("Chessboard") == null) BuildBoard();
    }

    /// <summary>
    /// Match the play area to an existing board (e.g. a Plane): moves the arena to the
    /// board's centre/top surface and sets squareSize so 8 squares span the board.
    /// </summary>
    public void FitToBoard(Renderer board)
    {
        Bounds b = board.bounds;
        transform.position = new Vector3(b.center.x, b.max.y, b.center.z);
        transform.rotation = Quaternion.identity;
        squareSize = Mathf.Min(b.size.x, b.size.z) / squaresPerSide;
        buildBoardOnPlay = false;
    }

    public void Register(LightCycle c) { if (!cycles.Contains(c)) cycles.Add(c); }
    public void Unregister(LightCycle c) { cycles.Remove(c); }

    // ---------------------------------------------------------------- bounds

    public bool IsInside(Vector2 p)
    {
        Vector2 d = p - Center;
        float h = HalfSize + 0.001f;
        return Mathf.Abs(d.x) <= h && Mathf.Abs(d.y) <= h;
    }

    public Vector2 ClampInside(Vector2 p)
    {
        Vector2 c = Center;
        float h = HalfSize - 0.01f;
        return new Vector2(Mathf.Clamp(p.x, c.x - h, c.x + h), Mathf.Clamp(p.y, c.y - h, c.y + h));
    }

    // ---------------------------------------------------------------- queries

    /// <summary>True if moving from a to b crosses any trail.</summary>
    public bool MoveHitsTrail(LightCycle mover, Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float len = delta.magnitude;
        if (len < 1e-6f) return false;
        return TrailDistance(mover, from, delta / len) <= len;
    }

    /// <summary>Distance along dir until a trail or the board edge (capped at maxDistance).</summary>
    public float FreeDistance(LightCycle mover, Vector2 origin, Vector2 dir, float maxDistance)
    {
        float d = Mathf.Min(TrailDistance(mover, origin, dir), WallDistance(origin, dir));
        return Mathf.Min(d, maxDistance);
    }

    float TrailDistance(LightCycle mover, Vector2 o, Vector2 d)
    {
        float best = float.PositiveInfinity;
        for (int c = 0; c < cycles.Count; c++)
        {
            LightCycle cycle = cycles[c];
            var t = cycle.Trail;
            // Your own newest trail (selfCollisionGrace seconds) is ignored: you're standing on the end of it.
            float newest = cycle == mover ? Time.time - cycle.selfCollisionGrace : float.PositiveInfinity;
            for (int i = 0; i < t.Count - 1; i++)
            {
                if (t[i + 1].time > newest) break;
                float hit = RayHit(o, d, t[i].pos, t[i + 1].pos);
                if (hit >= 0f && hit < best) best = hit;
            }
        }
        return best;
    }

    float WallDistance(Vector2 o, Vector2 d)
    {
        Vector2 c = Center;
        float h = HalfSize;
        float tx = d.x > 1e-6f ? (c.x + h - o.x) / d.x : d.x < -1e-6f ? (c.x - h - o.x) / d.x : float.PositiveInfinity;
        float ty = d.y > 1e-6f ? (c.y + h - o.y) / d.y : d.y < -1e-6f ? (c.y - h - o.y) / d.y : float.PositiveInfinity;
        return Mathf.Max(0f, Mathf.Min(tx, ty));
    }

    /// <summary>Ray (origin o, unit dir d) vs segment p-q. Returns hit distance or -1.</summary>
    static float RayHit(Vector2 o, Vector2 d, Vector2 p, Vector2 q)
    {
        Vector2 e = q - p, w = p - o;
        float denom = Cross(d, e);

        if (Mathf.Abs(denom) < 1e-6f)
        {
            // Parallel. Only a hit if it lies on the same line (e.g. driving into the end of a wall).
            if (Mathf.Abs(Cross(w, d)) > 1e-3f) return -1f;
            float tp = Vector2.Dot(p - o, d), tq = Vector2.Dot(q - o, d);
            float near = Mathf.Min(tp, tq), far = Mathf.Max(tp, tq);
            if (far < 0f) return -1f;
            return Mathf.Max(near, 0f);
        }

        float t = Cross(w, e) / denom;
        float u = Cross(w, d) / denom;
        return (t >= 0f && u >= 0f && u <= 1f) ? t : -1f;
    }

    static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    // ---------------------------------------------------------------- board visuals

    [ContextMenu("Build Chessboard")]
    public void BuildBoard()
    {
        Transform old = transform.Find("Chessboard");
        if (old) DestroySafe(old.gameObject);
        if (!lightSquare || !darkSquare) return;

        Transform root = new GameObject("Chessboard").transform;
        root.SetParent(transform, false);
        float h = HalfSize;

        for (int x = 0; x < squaresPerSide; x++)
        for (int z = 0; z < squaresPerSide; z++)
        {
            GameObject sq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroySafe(sq.GetComponent<Collider>());
            sq.name = $"Square {x},{z}";
            sq.transform.SetParent(root, false);
            sq.transform.localPosition = new Vector3(-h + (x + 0.5f) * squareSize, 0f, -h + (z + 0.5f) * squareSize);
            sq.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sq.transform.localScale = new Vector3(squareSize, squareSize, 1f);
            sq.GetComponent<Renderer>().sharedMaterial = (x + z) % 2 == 0 ? darkSquare : lightSquare;
        }
    }

    static void DestroySafe(Object o)
    {
        if (!o) return;
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        float s = squaresPerSide * squareSize;
        Gizmos.DrawWireCube(transform.position, new Vector3(s, 0.01f, s));
    }
}
