using UnityEngine;

// =====================================================================
//  NPC brain - a Finite State Machine (FSM)
//
//  Skeleton / structure: AI-assisted
//  Logic inside the TODO sections: written by <Michael Kenny>
//
//  The NPC is always in exactly ONE state:
//     Wander      - drive around, sometimes turn at random
//     Avoid       - something is in front of me, turn away from it
//     Eliminated  - out of lives, do nothing
//
//  This script never moves the cycle itself. It only DECIDES when to
//  turn, then calls cycle.Turn(-1) for left or cycle.Turn(1) for right.
//  LightCycle.cs does the moving, trail and lives.
// =====================================================================
[RequireComponent(typeof(LightCycle))]
public class NpcCycleAI : MonoBehaviour
{
    public enum State { Wander, Avoid, Eliminated }

    [Header("Debug - watch this change in the Inspector while playing")]
    public State currentState = State.Wander;

    [Header("Settings (tune these!)")]
    [Tooltip("How far ahead (in metres) the NPC checks for trails and walls.")]
    public float lookAhead = 6f;

    [Tooltip("Minimum seconds between turns. Higher = slower reactions = easier NPC.")]
    public float turnCooldown = 0.3f;

    [Tooltip("Roughly how many random turns per second while wandering.")]
    public float wanderTurnChance = 0.3f;

    LightCycle cycle;      // the LightCycle on this same GameObject
    float nextTurnTime;    // the earliest time (Time.time) we are allowed to turn again

    void Awake()
    {
        cycle = GetComponent<LightCycle>();
    }

    void Update()
    {
        // Don't think during the countdown or after the round ends.
        if (!cycle.IsRunning) return;

        // if the cycle is no longer alive, switch to the Eliminated state.
        // (Use cycle.IsAlive and your ChangeState method.)
        if (!cycle.IsAlive)
        {
            ChangeState(State.Eliminated);
            return;
        }

        // Run the code for whichever state we're in.
        switch (currentState)
        {
            case State.Wander:
                UpdateWander();
                break;

            case State.Avoid:
                UpdateAvoid();
                break;

            case State.Eliminated:
                // Out of the game: nothing to do.
                break;
        }
    }

    // ------------------------------------------------------------ states

    void UpdateWander()
    {
        //if there is danger ahead, change to the Avoid state and stop here (return).
        if (DangerAhead())
        {
            ChangeState(State.Avoid);
            return;
        }


        //
        //          
        // Pick left (-1) or right (1) at random, then call DoTurn(...).
        if (CanTurn() && Random.value < wanderTurnChance * Time.deltaTime)
        {
            int direction = Random.value < 0.5f ? -1 : 1;
            DoTurn(direction);
        }

    }

    void UpdateAvoid()
    {
        //if we're not allowed to turn yet, stop here (return).
        if (!CanTurn())
        {
            return;
        }

        //measure how much free space there is to the LEFT and to the RIGHT.
        float leftSpace = SpaceInDirection(-cycle.Right2D);
        float rightSpace = SpaceInDirection(cycle.Right2D);

        //turn towards whichever side has MORE space.
        if (leftSpace > rightSpace)
        {
            DoTurn(-1); // turn left
        }
        else
        {
            DoTurn(1); // turn right
        }

        
        ChangeState(State.Wander);
    }

    // ------------------------------------------------------------ helpers

    void ChangeState(State newState)
    {
   
        if (newState == currentState)
            return;

        currentState = newState;
        Debug.Log("NPC state changed to: " + newState);
    }

    /// True if a trail or wall is closer than lookAhead in front of us.
    bool DangerAhead()
    {
        
        float freeSpaceAhead = SpaceInDirection(cycle.Dir2D);
        return freeSpaceAhead < lookAhead;
    }

    /// How far we could drive in a direction before hitting something.
    float SpaceInDirection(Vector2 direction)
    {
        
        // Arguments: who is asking, where from, which way, and the max distance to check.
        return Arena.Instance.FreeDistance(cycle, cycle.Pos2D, direction, lookAhead * 3f);
    }

    bool CanTurn()
    {
        return Time.time >= nextTurnTime;
    }

    void DoTurn(int direction)
    {
        cycle.Turn(direction);                      // -1 = left, 1 = right
        nextTurnTime = Time.time + turnCooldown;    // wait before the next turn
    }
}
