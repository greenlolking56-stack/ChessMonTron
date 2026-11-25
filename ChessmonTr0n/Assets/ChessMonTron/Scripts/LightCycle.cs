using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Core light cycle used by BOTH the player and the NPCs.
/// - Always moving forward. Steers smoothly (Steer) or snaps 90° (Turn).
/// - Speed grows the longer you stay alive; losing a life resets it.
/// - 3 lives, 3 seconds of i-frames after losing one.
/// - Leaves a moving-tail trail wall: each piece lives for trailLifetime seconds,
///   fading out over its last fadeDuration seconds.
/// Collision is done mathematically against trail line segments (no physics),
/// so nothing tunnels through walls at high speed.
/// </summary>
public class LightCycle : MonoBehaviour
{
    public struct TrailPoint
    {
        public Vector2 pos;   // XZ position
        public float time;    // Time.time when this point was laid down
        public TrailPoint(Vector2 p, float t) { pos = p; time = t; }
    }

    [Header("Identity")]
    public string displayName = "Cycle";
    public bool isPlayer;
    [ColorUsage(true, true)] public Color trailColor = new Color(0f, 0.9f, 1f, 1f);
    [Tooltip("Visual body, hidden when this cycle is eliminated (optional).")]
    public GameObject bodyVisual;

    [Header("Lives")]
    public int startingLives = 3;
    public float invulnerabilityTime = 3f;

    [Header("Speed (used when there is no Speed Reference, i.e. the player)")]
    public float baseSpeed = 8f;
    [Tooltip("Units/sec gained per second alive.")]
    public float accelerationPerSecond = 0.4f;
    public float maxSpeed = 30f;

    [Header("Speed (NPCs: follow the reference cycle minus an offset)")]
    [Tooltip("If set, speed = reference speed - speedOffset. GameManager sets this to the player for NPCs.")]
    public LightCycle speedReference;
    public float speedOffset = 4f;
    public float minSpeed = 3f;

    [Header("Steering")]
    [Tooltip("While steering, a new trail point is added every this many degrees. Smaller = smoother curves.")]
    public float curveResolution = 3f;
    [Tooltip("Your own trail can't hit you for this many seconds after it's laid down (so curves don't hit themselves).")]
    public float selfCollisionGrace = 0.3f;

    [Header("Trail")]
    [Tooltip("How long each piece of trail exists before it disappears.")]
    public float trailLifetime = 5f;
    [Tooltip("The oldest part of the trail fades out over this many seconds.")]
    public float fadeDuration = 1.5f;
    public float wallHeight = 1.2f;
    [Tooltip("Transparent material that uses vertex colour, e.g. URP Particles/Unlit (Transparent, Additive).")]
    public Material trailMaterial;

    [Header("I-frame blink (optional)")]
    public Renderer[] blinkRenderers;
    public float blinkRate = 12f;

    public event Action<LightCycle> LifeLost;
    public event Action<LightCycle> Eliminated;
    public event Action<LightCycle, int> Turned;

    public int Lives { get; private set; }
    public bool IsAlive => Lives > 0;
    public bool IsRunning { get; private set; }
    public bool IsInvulnerable => Time.time < invulnerableUntil;
    public float TimeAlive { get; private set; }
    public float CurrentSpeed { get; private set; }
    /// <summary>Facing angle in degrees around Y (0 = +Z, 90 = +X).</summary>
    public float Yaw { get; private set; }
    public Vector2 Pos2D => new Vector2(transform.position.x, transform.position.z);
    public Vector2 Dir2D { get { float r = Yaw * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(r), Mathf.Cos(r)); } }
    public Vector2 Right2D { get { Vector2 d = Dir2D; return new Vector2(d.y, -d.x); } }
    /// <summary>Trail polyline from oldest (tail) to newest (head).</summary>
    public IReadOnlyList<TrailPoint> Trail => trail;

    readonly List<TrailPoint> corners = new List<TrailPoint>();
    readonly List<TrailPoint> trail = new List<TrailPoint>();
    TrailPoint deathPoint;
    float invulnerableUntil;
    float pendingSteer;      // degrees/sec requested this frame
    float lastCornerYaw;

    GameObject trailObject;
    Mesh trailMesh;
    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Color> cols = new List<Color>();
    readonly List<int> tris = new List<int>();

    public static Vector2 HeadingToDir(int h)
    {
        switch (((h % 4) + 4) % 4)
        {
            case 0: return Vector2.up;    // +Z
            case 1: return Vector2.right; // +X
            case 2: return Vector2.down;  // -Z
            default: return Vector2.left; // -X
        }
    }

    void Awake()
    {
        Yaw = transform.eulerAngles.y;
        Lives = startingLives;
        CreateTrailObject();
    }

    void Start()
    {
        Arena.Instance.Register(this);
        ResetCycle(transform.position, Yaw);
    }

    void OnDestroy()
    {
        if (Arena.Instance) Arena.Instance.Unregister(this);
        if (trailObject) Destroy(trailObject);
        if (trailMesh) Destroy(trailMesh);
    }

    // ---------------------------------------------------------------- control

    /// <summary>Put the cycle back at a spawn point with full lives (new round).</summary>
    public void ResetCycle(Vector3 position, float yaw)
    {
        Lives = startingLives;
        TimeAlive = 0f;
        invulnerableUntil = 0f;
        pendingSteer = 0f;
        transform.position = position;
        SetYaw(yaw);
        lastCornerYaw = Yaw;
        corners.Clear();
        corners.Add(new TrailPoint(Pos2D, Time.time));
        CurrentSpeed = ComputeSpeed();
        if (bodyVisual) bodyVisual.SetActive(true);
        SetBlinkVisible(true);
    }

    /// <summary>Start/stop movement. Starting begins a fresh trail.</summary>
    public void SetRunning(bool run)
    {
        if (run && !IsRunning)
        {
            corners.Clear();
            corners.Add(new TrailPoint(Pos2D, Time.time));
        }
        IsRunning = run;
    }

    /// <summary>Instant 90° turn. direction &lt; 0 = left, &gt; 0 = right.</summary>
    public void Turn(int direction)
    {
        if (!IsAlive || !IsRunning || direction == 0) return;
        AddCorner();
        SetYaw(Yaw + (direction > 0 ? 90f : -90f));
        lastCornerYaw = Yaw;
        Turned?.Invoke(this, direction);
    }

    /// <summary>Smooth steering for this frame, in degrees per second (negative = left).</summary>
    public void Steer(float degreesPerSecond)
    {
        pendingSteer = degreesPerSecond;
    }

    void SetYaw(float yaw)
    {
        Yaw = Mathf.Repeat(yaw, 360f);
        transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
    }

    void AddCorner()
    {
        corners.Add(new TrailPoint(Pos2D, Time.time));
    }

    // ---------------------------------------------------------------- update

    void Update()
    {
        if (IsAlive && IsRunning) Move(Time.deltaTime);
        UpdateBlink();
    }

    void LateUpdate()
    {
        RebuildTrail();
        BuildMesh();
    }

    void Move(float dt)
    {
        Arena arena = Arena.Instance;

        TimeAlive += dt;
        CurrentSpeed = ComputeSpeed();

        // Smooth steering: rotate, and drop a trail point every few degrees so the wall curves.
        if (pendingSteer != 0f)
        {
            SetYaw(Yaw + pendingSteer * dt);
            if (Mathf.Abs(Mathf.DeltaAngle(lastCornerYaw, Yaw)) >= curveResolution)
            {
                AddCorner();
                lastCornerYaw = Yaw;
            }
            pendingSteer = 0f;
        }

        Vector2 from = Pos2D;
        Vector2 to = from + Dir2D * CurrentSpeed * dt;

        bool hitWall = !arena.IsInside(to);
        if (hitWall) to = arena.ClampInside(to);
        bool hitTrail = !IsInvulnerable && arena.MoveHitsTrail(this, from, to);

        transform.position = new Vector3(to.x, transform.position.y, to.y);

        if (hitTrail || (hitWall && !IsInvulnerable)) LoseLife();

        // Board edge acts as a wall: slide along it.
        if (hitWall && IsAlive) SlideAlongWall(to);
    }

    float ComputeSpeed()
    {
        if (speedReference != null)
            return Mathf.Max(minSpeed, speedReference.CurrentSpeed - speedOffset);
        return Mathf.Min(maxSpeed, baseSpeed + accelerationPerSecond * TimeAlive);
    }

    void LoseLife()
    {
        Lives--;
        TimeAlive = 0f;              // speed resets
        CurrentSpeed = ComputeSpeed();

        if (Lives <= 0)
        {
            Lives = 0;
            deathPoint = new TrailPoint(Pos2D, Time.time);
            if (bodyVisual) bodyVisual.SetActive(false);
            LifeLost?.Invoke(this);
            Eliminated?.Invoke(this);
            return;
        }

        invulnerableUntil = Time.time + invulnerabilityTime;
        LifeLost?.Invoke(this);
    }

    /// <summary>After hitting the board edge, point along the wall (the way you were already leaning).</summary>
    void SlideAlongWall(Vector2 p)
    {
        Arena arena = Arena.Instance;
        Vector2 d = p - arena.Center2D;
        float h = arena.HalfSize - 0.05f;
        bool onX = Mathf.Abs(d.x) >= h;   // hit an east/west wall
        bool onZ = Mathf.Abs(d.y) >= h;   // hit a north/south wall

        Vector2 newDir;
        if (onX && onZ)
        {
            newDir = new Vector2(0f, -Mathf.Sign(d.y)); // corner: run along the side wall, away from the corner
        }
        else
        {
            Vector2 tangent = onX ? Vector2.up : Vector2.right;
            float dot = Vector2.Dot(Dir2D, tangent);
            if (Mathf.Abs(dot) < 0.05f)
            {
                // Hit it head-on: go whichever way has more room.
                float a = arena.FreeDistance(this, p, tangent, 1000f);
                float b = arena.FreeDistance(this, p, -tangent, 1000f);
                newDir = a >= b ? tangent : -tangent;
            }
            else newDir = dot > 0f ? tangent : -tangent;
        }

        AddCorner();
        SetYaw(Mathf.Atan2(newDir.x, newDir.y) * Mathf.Rad2Deg);
        lastCornerYaw = Yaw;
    }

    // ---------------------------------------------------------------- trail

    void RebuildTrail()
    {
        trail.Clear();
        float now = Time.time;
        float cutoff = now - trailLifetime;
        TrailPoint head = IsAlive ? new TrailPoint(Pos2D, now) : deathPoint;

        // Drop corners whose following point has also expired.
        while (corners.Count > 0)
        {
            TrailPoint next = corners.Count > 1 ? corners[1] : head;
            if (next.time <= cutoff) corners.RemoveAt(0);
            else break;
        }
        if (corners.Count == 0) return; // whole trail gone (eliminated cycle)

        // Tail: slide along the oldest segment so the trail shrinks smoothly.
        TrailPoint first = corners[0];
        TrailPoint second = corners.Count > 1 ? corners[1] : head;
        if (first.time < cutoff)
        {
            float t = Mathf.InverseLerp(first.time, second.time, cutoff);
            trail.Add(new TrailPoint(Vector2.Lerp(first.pos, second.pos, t), cutoff));
        }
        else trail.Add(first);

        for (int i = 1; i < corners.Count; i++) trail.Add(corners[i]);
        trail.Add(head);
    }

    void CreateTrailObject()
    {
        trailObject = new GameObject(displayName + " Trail");
        var mf = trailObject.AddComponent<MeshFilter>();
        var mr = trailObject.AddComponent<MeshRenderer>();
        trailMesh = new Mesh { name = displayName + " Trail" };
        trailMesh.MarkDynamic();
        mf.sharedMesh = trailMesh;
        mr.sharedMaterial = trailMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    void BuildMesh()
    {
        verts.Clear(); cols.Clear(); tris.Clear();
        float y0 = Arena.Instance ? Arena.Instance.transform.position.y : 0f;
        float y1 = y0 + wallHeight;
        float now = Time.time;

        for (int i = 0; i < trail.Count - 1; i++)
        {
            TrailPoint a = trail[i], b = trail[i + 1];
            if ((b.pos - a.pos).sqrMagnitude < 1e-6f) continue;

            int v = verts.Count;
            verts.Add(new Vector3(a.pos.x, y0, a.pos.y));
            verts.Add(new Vector3(a.pos.x, y1, a.pos.y));
            verts.Add(new Vector3(b.pos.x, y0, b.pos.y));
            verts.Add(new Vector3(b.pos.x, y1, b.pos.y));

            Color ca = ColorAt(a.time, now), cb = ColorAt(b.time, now);
            cols.Add(ca); cols.Add(ca); cols.Add(cb); cols.Add(cb);

            // front faces
            tris.Add(v); tris.Add(v + 1); tris.Add(v + 3);
            tris.Add(v); tris.Add(v + 3); tris.Add(v + 2);
            // back faces (so walls are visible from both sides with any material)
            tris.Add(v); tris.Add(v + 3); tris.Add(v + 1);
            tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
        }

        trailMesh.Clear();
        trailMesh.SetVertices(verts);
        trailMesh.SetColors(cols);
        trailMesh.SetTriangles(tris, 0);
        trailMesh.RecalculateBounds();
    }

    Color ColorAt(float pointTime, float now)
    {
        float remaining = trailLifetime - (now - pointTime);
        float alpha = fadeDuration > 0f ? Mathf.Clamp01(remaining / fadeDuration) : 1f;
        Color c = trailColor;
        c.a *= alpha;
        return c;
    }

    // ---------------------------------------------------------------- i-frame blink

    void UpdateBlink()
    {
        bool visible = !(IsAlive && IsInvulnerable) || Mathf.Repeat(Time.time * blinkRate, 1f) < 0.5f;
        SetBlinkVisible(visible);
    }

    void SetBlinkVisible(bool visible)
    {
        if (blinkRenderers == null) return;
        foreach (var r in blinkRenderers)
            if (r && r.enabled != visible) r.enabled = visible;
    }
}
