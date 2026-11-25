using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using TMPro;

/// <summary>
/// Runs a round: countdown, start everyone, win when all NPCs are out of lives,
/// lose when the player is. Sets every NPC to (player speed - npcSpeedOffset).
/// Spawn points are wherever the cycles are placed in the scene (rotation snapped to 90°).
/// </summary>
public class GameManager : MonoBehaviour
{
    public LightCycle player;
    public List<LightCycle> npcs = new List<LightCycle>();

    [Tooltip("NPCs move this many units/sec slower than the player.")]
    public float npcSpeedOffset = 4f;
    public float countdownSeconds = 3f;
    public bool startOnPlay = true;

    [Tooltip("Optional text that shows the countdown / GO / YOU WIN / GAME OVER.")]
    public TMP_Text statusLabel;

    [Header("Events (hook up UI text, audio, haptics here)")]
    [Tooltip("Countdown / GO / YOU WIN / GAME OVER. Drag a TextMeshPro text in and pick 'text'.")]
    public UnityEvent<string> onStatusText;
    public UnityEvent onRoundStart;
    public UnityEvent onWin;
    public UnityEvent onLose;
    public UnityEvent<LightCycle> onLifeLost;
    public UnityEvent<LightCycle> onEliminated;

    struct Spawn { public Vector3 pos; public float yaw; }
    readonly Dictionary<LightCycle, Spawn> spawns = new Dictionary<LightCycle, Spawn>();
    bool roundOver;

    void Awake()
    {
        foreach (var c in AllCycles())
        {
            spawns[c] = new Spawn
            {
                pos = c.transform.position,
                yaw = c.transform.eulerAngles.y
            };
            c.LifeLost += HandleLifeLost;
            c.Eliminated += HandleEliminated;
        }

        if (player) player.isPlayer = true;
        foreach (var n in npcs)
        {
            if (!n) continue;
            n.speedReference = player;
            n.speedOffset = npcSpeedOffset;
        }
    }

    void Start()
    {
        if (startOnPlay) StartRound();
    }

    /// <summary>Reset everyone and start a new round (hook this to a "Play again" button).</summary>
    public void StartRound()
    {
        StopAllCoroutines();
        StartCoroutine(RoundRoutine());
    }

    IEnumerator RoundRoutine()
    {
        roundOver = false;
        foreach (var c in AllCycles())
        {
            c.SetRunning(false);
            Spawn s = spawns[c];
            c.ResetCycle(s.pos, s.yaw);
        }

        for (int i = Mathf.CeilToInt(countdownSeconds); i > 0; i--)
        {
            SetStatus(i.ToString());
            yield return new WaitForSeconds(1f);
        }

        SetStatus("GO!");
        foreach (var c in AllCycles()) c.SetRunning(true);
        onRoundStart?.Invoke();

        yield return new WaitForSeconds(1f);
        if (!roundOver) SetStatus("");
    }

    void SetStatus(string text)
    {
        if (statusLabel) statusLabel.text = text;
        onStatusText?.Invoke(text);
    }

    void HandleLifeLost(LightCycle c) => onLifeLost?.Invoke(c);

    void HandleEliminated(LightCycle c)
    {
        onEliminated?.Invoke(c);
        if (roundOver) return;

        if (c == player) EndRound(false);
        else if (npcs.TrueForAll(n => !n || !n.IsAlive)) EndRound(true);
    }

    void EndRound(bool won)
    {
        roundOver = true;
        foreach (var c in AllCycles()) c.SetRunning(false);
        SetStatus(won ? "YOU WIN" : "GAME OVER");
        if (won) onWin?.Invoke(); else onLose?.Invoke();
    }

    IEnumerable<LightCycle> AllCycles()
    {
        if (player) yield return player;
        foreach (var n in npcs) if (n) yield return n;
    }
}
