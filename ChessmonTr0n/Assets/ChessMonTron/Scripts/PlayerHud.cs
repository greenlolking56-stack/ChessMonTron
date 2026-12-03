using TMPro;
using UnityEngine;

// =====================================================================
//  Player HUD - shows the player's lives and speed on a text in VR.
//
//  
//  written by Michael Kenny
// =====================================================================
public class PlayerHud : MonoBehaviour
{
    [Tooltip("The player's LightCycle (drag the Player object in here).")]
    public LightCycle player;

    [Tooltip("The text that shows the info (the HUD Text object).")]
    public TMP_Text label;

    void Update()
    {

        if (!player || !label)
        {
            return;
        }

        
        int speed = Mathf.RoundToInt(player.CurrentSpeed);


        label.text = "LIVES " + player.Lives + "    SPEED " + speed;


        if (player.IsAlive && player.IsInvulnerable)
        {
            label.text += "\nSHIELD";
        }
    }
}
