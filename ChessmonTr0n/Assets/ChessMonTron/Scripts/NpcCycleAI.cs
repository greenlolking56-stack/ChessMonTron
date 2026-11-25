using UnityEngine;

/// <summary>
/// Simple NPC brain for a LightCycle:
/// 1. Avoid: if a wall/trail is within look-ahead distance, turn to the side with more room.
/// 2. Hunt: now and then, swing toward the player's predicted path to cut them off.
/// 3. Wander: occasional random turns into open space so they don't feel robotic.
/// Speed is handled by LightCycle (player speed - 4, set up by GameManager).
/// </summary>
[RequireComponent(typeof(LightCycle))]
public class NpcCycleAI : MonoBehaviour
{
    [Tooltip("Who to hunt. Defaults to the cycle's speed reference (the player).")]
    public LightCycle target;

    [Header("Avoidance")]
    [Tooltip("Look ahead this many seconds of travel.")]
    public float lookAheadSeconds = 0.5f;
    public float minLookAhead = 2.5f;
    [Tooltip("Minimum time between turns. Higher = dumber, easier NPCs.")]
    public float turnCooldown = 0.15f;

    [Header("Personality")]
    [Tooltip("Average random turns per second.")]
    [Range(0f, 2f)] public float wanderPerSecond = 0.3f;
    [Tooltip("Average hunting attempts per second.")]
    [Range(0f, 3f)] public float huntPerSecond = 1f;
    public float huntRange = 35f;
    [Tooltip("How far ahead (seconds) to predict the target's position.")]
    public float predictSeconds = 1f;

    LightCycle cycle;
    float nextTurnTime;

    void Awake() { cycle = GetComponent<LightCycle>(); }

    void Start()
    {
        if (!target) target = cycle.speedReference;
    }

    void Update()
    {
        if (!cycle.IsAlive || !cycle.IsRunning || Time.time < nextTurnTime) return;

        Arena arena = Arena.Instance;
        Vector2 pos = cycle.Pos2D;
        Vector2 fwdDir = cycle.Dir2D;
        Vector2 rightDir = cycle.Right2D;
        Vector2 leftDir = -rightDir;

        float look = Mathf.Max(minLookAhead, cycle.CurrentSpeed * lookAheadSeconds);
        float probe = look * 6f;
        float fwd = arena.FreeDistance(cycle, pos, fwdDir, probe);
        float left = arena.FreeDistance(cycle, pos, leftDir, probe);
        float right = arena.FreeDistance(cycle, pos, rightDir, probe);

        int turn = 0;

        if (fwd < look)
        {
            // Danger ahead: take the roomiest option (staying straight if both sides are worse).
            if (Mathf.Max(left, right) > fwd) turn = right >= left ? 1 : -1;
        }
        else
        {
            if (Chance(huntPerSecond)) turn = HuntTurn(pos, fwdDir, rightDir, left, right, look);

            if (turn == 0 && Chance(wanderPerSecond))
            {
                int dir = Random.value < 0.5f ? -1 : 1;
                float space = dir > 0 ? right : left;
                if (space > look * 2f) turn = dir;
            }
        }

        if (turn != 0)
        {
            cycle.Turn(turn);
            nextTurnTime = Time.time + turnCooldown;
        }
    }

    int HuntTurn(Vector2 pos, Vector2 fwd, Vector2 right, float leftSpace, float rightSpace, float look)
    {
        if (!target || !target.IsAlive) return 0;

        Vector2 aim = target.Pos2D + target.Dir2D * target.CurrentSpeed * predictSeconds;
        Vector2 to = aim - pos;
        if (to.sqrMagnitude > huntRange * huntRange) return 0;

        float ahead = Vector2.Dot(to, fwd);
        float side = Vector2.Dot(to, right);

        // Already roughly heading at the target's predicted spot: keep going.
        if (ahead > 0f && Mathf.Abs(side) < Mathf.Abs(ahead)) return 0;

        int dir = side > 0f ? 1 : -1;
        float space = dir > 0 ? rightSpace : leftSpace;
        return space > look * 2f ? dir : 0;
    }

    static bool Chance(float perSecond) => Random.value < perSecond * Time.deltaTime;
}
