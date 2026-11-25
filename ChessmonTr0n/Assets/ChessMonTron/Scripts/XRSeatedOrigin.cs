using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Goes on the player's "XR Rig". Sets the headset to seated tracking (your head starts at the
/// Camera Offset height, whatever your real height) and lets you recenter with the right
/// controller's A button or the R key. The camera and hands are moved by their
/// TrackedPoseDriver components, the same as an XR Interaction Toolkit XR Origin.
/// </summary>
public class XRSeatedOrigin : MonoBehaviour
{
    [Tooltip("On: head starts at the Camera Offset height (seated). Off: uses your real height above the floor.")]
    public bool seated = true;

    static readonly List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();
    bool applied, wasPressed;

    void Update()
    {
        if (!applied) applied = Apply();

        bool recenter = UnityEngine.InputSystem.Keyboard.current != null &&
                        UnityEngine.InputSystem.Keyboard.current.rKey.wasPressedThisFrame;

        var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool pressed = right.isValid && right.TryGetFeatureValue(CommonUsages.primaryButton, out bool p) && p;
        if (pressed && !wasPressed) recenter = true;
        wasPressed = pressed;

        if (recenter) Recenter();
    }

    bool Apply()
    {
        SubsystemManager.GetSubsystems(subsystems);
        if (subsystems.Count == 0) return false;
        foreach (var s in subsystems)
        {
            s.TrySetTrackingOriginMode(seated ? TrackingOriginModeFlags.Device : TrackingOriginModeFlags.Floor);
            if (seated) s.TryRecenter();
        }
        return true;
    }

    public void Recenter()
    {
        SubsystemManager.GetSubsystems(subsystems);
        foreach (var s in subsystems) s.TryRecenter();
    }
}
