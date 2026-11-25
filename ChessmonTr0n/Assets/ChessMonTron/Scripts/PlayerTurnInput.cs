using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Steers the player's cycle with the LEFT controller thumbstick.
/// Smooth: the stick steers like handlebars - push further to turn harder.
/// Snap:   flick left/right for an instant 90° turn.
/// Works with no setup (binds the left XR thumbstick itself). A/D or arrow keys for testing.
/// All the numbers here can be changed live in Play mode to tune the feel.
/// </summary>
[RequireComponent(typeof(LightCycle))]
public class PlayerTurnInput : MonoBehaviour
{
    public enum TurnMode { Smooth, Snap }

    [Tooltip("Smooth = steer like handlebars. Snap = flick for 90° turns.")]
    public TurnMode mode = TurnMode.Smooth;

    [Tooltip("Optional. Leave empty to use the built-in left-thumbstick binding.")]
    public InputActionReference turnAction;

    [Header("Smooth steering")]
    [Tooltip("Turn speed with the stick pushed all the way, in degrees per second.")]
    [Range(30f, 360f)] public float maxTurnSpeed = 140f;
    [Tooltip("Stick movement smaller than this is ignored (stops drift).")]
    [Range(0f, 0.5f)] public float deadzone = 0.15f;
    [Tooltip("1 = linear. Higher = gentle near the centre, sharp at the edge (fine control for small corrections).")]
    [Range(1f, 3f)] public float responseCurve = 1.6f;
    [Tooltip("How quickly steering reacts. Lower = smoother/heavier, higher = snappier.")]
    [Range(1f, 30f)] public float steeringResponsiveness = 12f;
    [Tooltip("Turn speed multiplier at the cycle's max speed (e.g. 0.6 = 40% less twitchy when fast).")]
    [Range(0.2f, 1f)] public float turnSpeedAtMaxSpeed = 0.7f;

    [Header("Snap turning")]
    [Range(0.1f, 1f)] public float pressThreshold = 0.6f;
    [Range(0f, 0.9f)] public float releaseThreshold = 0.3f;

    [Header("Other")]
    public bool keyboardFallback = true;
    public bool rumbleOnHit = true;

    LightCycle cycle;
    InputAction fallbackAction;
    bool armed = true;
    float smoothedInput;
    static readonly List<UnityEngine.XR.InputDevice> xrDevices = new List<UnityEngine.XR.InputDevice>();

    InputAction Action => turnAction != null && turnAction.action != null ? turnAction.action : fallbackAction;

    void Awake()
    {
        cycle = GetComponent<LightCycle>();
        cycle.LifeLost += OnLifeLost;

        if (turnAction == null || turnAction.action == null)
        {
            fallbackAction = new InputAction("Turn", InputActionType.Value, expectedControlType: "Vector2");
            fallbackAction.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
            fallbackAction.AddBinding("<XRController>{LeftHand}/thumbstick");
            fallbackAction.AddBinding("<Gamepad>/leftStick");
        }
    }

    void OnEnable() { Action?.Enable(); }
    void OnDisable() { fallbackAction?.Disable(); }

    void OnDestroy()
    {
        if (cycle) cycle.LifeLost -= OnLifeLost;
        fallbackAction?.Dispose();
    }

    void Update()
    {
        float x = Action != null ? Action.ReadValue<Vector2>().x : 0f;

        if (keyboardFallback && Keyboard.current != null)
        {
            var kb = Keyboard.current;
            if (mode == TurnMode.Smooth)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x = -1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x = 1f;
            }
            else
            {
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) cycle.Turn(-1);
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) cycle.Turn(1);
            }
        }

        if (mode == TurnMode.Smooth) SmoothSteer(x);
        else SnapTurn(x);
    }

    void SmoothSteer(float x)
    {
        // Deadzone, then rescale so steering starts from 0 just outside it.
        float mag = Mathf.Abs(x);
        float target = mag <= deadzone ? 0f : Mathf.Sign(x) * Mathf.Pow((mag - deadzone) / (1f - deadzone), responseCurve);

        // Ease toward the target so steering doesn't jerk.
        smoothedInput = Mathf.MoveTowards(smoothedInput, target, steeringResponsiveness * Time.deltaTime);

        // Slightly gentler turning at high speed.
        float speed01 = cycle.maxSpeed > cycle.baseSpeed
            ? Mathf.InverseLerp(cycle.baseSpeed, cycle.maxSpeed, cycle.CurrentSpeed) : 0f;
        float rate = maxTurnSpeed * Mathf.Lerp(1f, turnSpeedAtMaxSpeed, speed01);

        cycle.Steer(smoothedInput * rate);
    }

    void SnapTurn(float x)
    {
        smoothedInput = 0f;
        if (armed && Mathf.Abs(x) >= pressThreshold)
        {
            cycle.Turn(x > 0f ? 1 : -1);
            armed = false;
        }
        else if (!armed && Mathf.Abs(x) <= releaseThreshold)
        {
            armed = true;
        }
    }

    void OnLifeLost(LightCycle c)
    {
        if (!rumbleOnHit) return;
        UnityEngine.XR.InputDevices.GetDevicesWithCharacteristics(
            UnityEngine.XR.InputDeviceCharacteristics.Controller, xrDevices);
        foreach (var d in xrDevices) d.SendHapticImpulse(0u, 0.8f, 0.4f);
    }
}
