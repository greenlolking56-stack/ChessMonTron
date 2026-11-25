using TMPro;
using UnityEngine;

/// <summary>Shows the player's lives and speed on a text in front of them.</summary>
public class PlayerHud : MonoBehaviour
{
    public LightCycle player;
    public TMP_Text label;

    int lastLives = -1, lastSpeed = -1;
    bool lastInvuln;

    void Update()
    {
        if (!player || !label) return;
        int speed = Mathf.RoundToInt(player.CurrentSpeed);
        bool invuln = player.IsAlive && player.IsInvulnerable;
        if (player.Lives == lastLives && speed == lastSpeed && invuln == lastInvuln) return;

        lastLives = player.Lives; lastSpeed = speed; lastInvuln = invuln;
        label.text = $"LIVES {player.Lives}    SPEED {speed}" + (invuln ? "\n<size=60%>SHIELD</size>" : "");
    }
}
