using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// =====================================================================
//  Game Manager - runs one round:
//     1. put everyone back at their start position
//     2. countdown 3, 2, 1, GO!
//     3. let everyone drive
//     4. player out of lives -> GAME OVER,  all NPCs out of lives -> YOU WIN
//
//  
//  Logic inside the TODO sections: written by Michael Kenny
// =====================================================================
public class GameManager : MonoBehaviour
{
    [Header("Cycles")]
    public LightCycle player;
    public List<LightCycle> npcs = new List<LightCycle>();

    [Header("Settings")]
    [Tooltip("NPCs drive this much slower than the player.")]
    public float npcSpeedOffset = 4f;
    public int countdownSeconds = 3;

    [Header("UI")]
    [Tooltip("Text that shows 3, 2, 1, GO!, YOU WIN, GAME OVER.")]
    public TMP_Text statusLabel;

    // Everyone (player + NPCs) in one list, plus where each one started.
    // allCycles[i] started at spawnPositions[i], facing spawnYaws[i].
    readonly List<LightCycle> allCycles = new List<LightCycle>();
    readonly List<Vector3> spawnPositions = new List<Vector3>();
    readonly List<float> spawnYaws = new List<float>();
    bool roundOver;

    void Awake()
    {
        // Already done for you: put the player and every NPC into allCycles.
        allCycles.Add(player);
        allCycles.AddRange(npcs);


        for (int i = 0; i < allCycles.Count; i++)
        {
            spawnPositions.Add(allCycles[i].transform.position);
            spawnYaws.Add(allCycles[i].transform.eulerAngles.y);
            allCycles[i].Eliminated += OnCycleEliminated;
        }



        npcs.ForEach(npc => { npc.speedReference = player; npc.speedOffset = npcSpeedOffset; });
    }

    void Start()
    {
        StartRound();
    }


    public void StartRound()
    {
        StopAllCoroutines();
        StartCoroutine(RoundRoutine());
    }


    IEnumerator RoundRoutine()
    {
        roundOver = false;


        for (int i = 0; i < allCycles.Count; i++)
        {
            allCycles[i].SetRunning(false);
            allCycles[i].ResetCycle(spawnPositions[i], spawnYaws[i]);
        }


        SetStatus(countdownSeconds.ToString());
        for (int i = countdownSeconds; i > 0; i--)
        {
            SetStatus(i.ToString());
            yield return new WaitForSeconds(1f);
        }




        SetStatus("GO!");
        for (int i = 0; i < allCycles.Count; i++)
        {
            allCycles[i].SetRunning(true);

        }




        yield return new WaitForSeconds(1f);
        if (!roundOver)
        {
            SetStatus("");
        }





    }

    // LightCycle calls this (through the Eliminated event) when a cycle runs out of lives.
    void OnCycleEliminated(LightCycle cycle)
    {

        if (roundOver) return;
        if (cycle == player)
        {
            EndRound(false);
        }
        else if (AllNpcsOut())
        {
            EndRound(true);
        }
    }

    bool AllNpcsOut()
    {

        if (npcs.Count == 0) return true;
        for (int i = 0; i < npcs.Count; i++)
        {
            if (npcs[i].IsAlive)
            {
                return false;
            }
        }
        return true;
    }

    void EndRound(bool playerWon)
    {

        roundOver = true;
        for (int i = 0; i < allCycles.Count; i++)
        {
            allCycles[i].SetRunning(false);
        }
        SetStatus(playerWon ? "YOU WIN" : "GAME OVER");
    }

    // Already done for you: shows text on the status label (if there is one).
    void SetStatus(string text)
    {
        if (statusLabel) statusLabel.text = text;
    }
}
