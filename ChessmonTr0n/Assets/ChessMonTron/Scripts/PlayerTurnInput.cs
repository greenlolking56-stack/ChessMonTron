using UnityEngine;
using UnityEngine.InputSystem;

// =====================================================================
//  Player steering - the LEFT thumbstick steers the cycle like handlebars.
//  Push left/right further = turn harder. A/D keys also work for testing.
//
// 
//  written by Michael Kenny
//
//  This script never moves the cycle itself. It works out how hard to
//  turn, then calls cycle.Steer(degreesPerSecond). LightCycle.cs does the rest.
// =====================================================================
[RequireComponent(typeof(LightCycle))]
public class PlayerTurnInput : MonoBehaviour
{
    [Header("Settings (tune these!)")]
    [Tooltip("How fast the cycle turns with the stick pushed all the way, in degrees per second.")]
    public float turnSpeed = 120f;

    [Tooltip("Stick movement smaller than this is ignored, so the cycle doesn't drift.")]
    [Range(0f, 0.5f)] public float deadzone = 0.15f;

    LightCycle cycle;
    InputAction stick;   // the left thumbstick

    void Awake()
    {
        cycle = GetComponent<LightCycle>();


        stick = new InputAction("Steer", InputActionType.Value, expectedControlType: "Vector2");
        stick.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        stick.AddBinding("<XRController>{LeftHand}/thumbstick");
        stick.AddBinding("<Gamepad>/leftStick");
    }

    void OnEnable() { stick.Enable(); }
    void OnDisable() { stick.Disable(); }

    void Update()
    {

        float steering = stick.ReadValue<Vector2>().x;


        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed)
            {
                steering = -1f;
            }
            else if (Keyboard.current.dKey.isPressed)
            {
                steering = 1f;
            }
        }


        steering = Mathf.Abs(steering) < deadzone ? 0f : steering;


        cycle.Steer(steering * turnSpeed);
    }
}
