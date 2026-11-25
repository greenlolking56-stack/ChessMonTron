using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Moves the camera with the VR headset (seated). Put it on the camera, parented under
/// a "Camera Rig" on the player cycle. Does nothing when no headset is running,
/// so the game still plays flat in the editor. Press R (or the right controller's
/// primary button) to recenter.
/// </summary>
public class XRHeadTracker : MonoBehaviour
{
    public bool trackPosition = true;

    bool originSet;
    static readonly List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();

    void OnEnable() { Application.onBeforeRender += UpdatePose; }
    void OnDisable() { Application.onBeforeRender -= UpdatePose; }

    void Update()
    {
        if (!originSet) originSet = SetSeatedOrigin();

        bool recenter = UnityEngine.InputSystem.Keyboard.current != null &&
                        UnityEngine.InputSystem.Keyboard.current.rKey.wasPressedThisFrame;
        var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (right.isValid && right.TryGetFeatureValue(CommonUsages.primaryButton, out bool pressed) && pressed && !wasPressed)
            recenter = true;
        wasPressed = right.isValid && right.TryGetFeatureValue(CommonUsages.primaryButton, out bool p) && p;
        if (recenter) Recenter();

        UpdatePose();
    }
    bool wasPressed;

    bool SetSeatedOrigin()
    {
        SubsystemManager.GetSubsystems(subsystems);
        if (subsystems.Count == 0) return false;
        foreach (var s in subsystems)
        {
            s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Device);
            s.TryRecenter();
        }
        return true;
    }

    public void Recenter()
    {
        SubsystemManager.GetSubsystems(subsystems);
        foreach (var s in subsystems) s.TryRecenter();
    }

    void UpdatePose()
    {
        var head = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
        if (!head.isValid) head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (!head.isValid) return;

        if (head.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion rot) ||
            head.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
            transform.localRotation = rot;

        if (trackPosition &&
            (head.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 pos) ||
             head.TryGetFeatureValue(CommonUsages.devicePosition, out pos)))
            transform.localPosition = pos;
    }
}
