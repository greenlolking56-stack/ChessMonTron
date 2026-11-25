using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.OpenXR;

/// <summary>
/// Menu: ChessMonTron > Set Up VR
/// Builds the same kind of rig as an XR Interaction Toolkit "XR Origin (VR)", riding on the Player cycle:
///
///   Player
///   └ XR Rig                    (XRSeatedOrigin: seated tracking + recenter)
///     └ Camera Offset           (seat height)
///       ├ Main Camera           (TrackedPoseDriver: headset)
///       ├ Left Hand Controller  (TrackedPoseDriver: left controller) + sphere
///       ├ Right Hand Controller (TrackedPoseDriver: right controller) + sphere
///       ├ Status Text / HUD Text
///
/// No teleport or smooth movement: the cycle does the moving, and the left stick snap-turns it.
/// Also turns on the OpenXR controller profiles and makes the king model the Player's body.
/// </summary>
public static class VrSetup
{
    static readonly string[] ControllerProfiles =
    {
        "OculusTouchControllerProfile",
        "MetaQuestTouchPlusControllerProfile",
        "MetaQuestTouchProControllerProfile",
        "ValveIndexControllerProfile",
        "HTCViveControllerProfile",
        "KHRSimpleControllerProfile",
    };

    const float KingHeight = 1.0f;
    public const float SeatHeight = 1.3f;
    const float SphereSize = 0.1f;
    const string MatDir = "Assets/ChessMonTron/Materials";

    [MenuItem("ChessMonTron/Set Up VR")]
    static void Run()
    {
        var log = new StringBuilder();
        EnableControllerProfiles(log);

        LightCycle player = FindPlayer();
        if (!player)
        {
            log.AppendLine("\nNo Player cycle in the open scene. Run ChessMonTron > Arena Builder first, then Set Up VR again.");
        }
        else
        {
            BuildRig(player, log);

            GameObject king = FindKing(player);
            if (king)
            {
                AttachAsBody(player, king);
                log.AppendLine($"'{king.name}' is now the Player's body and moves with you.");
            }
            else if (!HasKingBody(player))
            {
                log.AppendLine("No king model found in the scene. Drag the king into the scene and run this again.");
            }

            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Selection.activeGameObject = player.gameObject;
            log.AppendLine("\nSave the scene (Ctrl+S). To test, start Quest Link / Air Link (or SteamVR), then press Play.");
        }

        EditorUtility.DisplayDialog("ChessMonTron - VR setup", log.ToString(), "OK");
    }

    // ================================================================== OpenXR

    public static void EnableControllerProfiles(StringBuilder log)
    {
        foreach (var group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
        {
            OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (!settings) continue;

            int turnedOn = 0;
            foreach (var feature in settings.GetFeatures())
            {
                if (!feature || feature.enabled || !ControllerProfiles.Contains(feature.GetType().Name)) continue;
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
                turnedOn++;
            }
            EditorUtility.SetDirty(settings);
            log.AppendLine($"{group}: turned on {turnedOn} controller profile(s).");
        }
        AssetDatabase.SaveAssets();
    }

    // ================================================================== rig

    public static LightCycle FindPlayer()
    {
        foreach (var c in Object.FindObjectsByType<LightCycle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isPlayer || c.name == "Player") return c;
        return null;
    }

    public static void BuildRig(LightCycle player, StringBuilder log)
    {
        Transform rig = Child(player.transform, "XR Rig", Vector3.zero);
        if (!rig.GetComponent<XRSeatedOrigin>()) Undo.AddComponent<XRSeatedOrigin>(rig.gameObject);
        Transform offset = Child(rig, "Camera Offset", new Vector3(0f, SeatHeight, 0f));

        // Camera: reuse the old "Camera Rig" camera, or the scene's main camera.
        Transform oldRig = player.transform.Find("Camera Rig");
        Camera cam = offset.GetComponentInChildren<Camera>(true);
        if (!cam && oldRig) cam = oldRig.GetComponentInChildren<Camera>(true);
        if (!cam) cam = Camera.main;
        if (!cam)
        {
            cam = new GameObject("Main Camera").AddComponent<Camera>();
            Undo.RegisterCreatedObjectUndo(cam.gameObject, "VR setup");
        }
        if (cam.transform.parent != offset) Undo.SetTransformParent(cam.transform, offset, "VR setup");
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        cam.gameObject.name = "Main Camera";
        cam.gameObject.SetActive(true);
        cam.enabled = true;
        cam.tag = "MainCamera";
        cam.stereoTargetEye = StereoTargetEyeMask.Both;
        cam.nearClipPlane = 0.05f;
        if (!cam.GetComponent<AudioListener>()) Undo.AddComponent<AudioListener>(cam.gameObject);
        var oldTracker = cam.GetComponent<XRHeadTracker>();
        if (oldTracker) Undo.DestroyObjectImmediate(oldTracker);
        SetUpPoseDriver(cam.gameObject, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation", "<XRHMD>/trackingState");

        // Move anything else from the old rig (status / HUD text) under the camera offset.
        if (oldRig)
        {
            var children = new List<Transform>();
            foreach (Transform t in oldRig) children.Add(t);
            foreach (var t in children)
            {
                Vector3 local = t.localPosition;
                Undo.SetTransformParent(t, offset, "VR setup");
                t.localPosition = local;
                t.localRotation = Quaternion.identity;
            }
            Undo.DestroyObjectImmediate(oldRig.gameObject);
        }

        // Hands
        Color glow = player.trailColor;
        BuildHand(offset, "Left Hand Controller", "LeftHand", "LeftSphere", glow);
        BuildHand(offset, "Right Hand Controller", "RightHand", "RightSphere", glow);

        // Only the player's camera may render to the headset.
        int disabled = 0;
        foreach (var other in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (other == cam || !other.enabled) continue;
            Undo.RecordObject(other, "VR setup");
            other.enabled = false;
            var al = other.GetComponent<AudioListener>();
            if (al) { Undo.RecordObject(al, "VR setup"); al.enabled = false; }
            disabled++;
        }

        log.AppendLine("\nPlayer rig built: XR Rig > Camera Offset > Main Camera + Left/Right Hand Controllers.");
        if (disabled > 0) log.AppendLine($"Switched off {disabled} other camera(s).");
    }

    static void BuildHand(Transform offset, string name, string hand, string sphereName, Color color)
    {
        Transform t = Child(offset, name, Vector3.zero);
        string usage = "{" + hand + "}";
        SetUpPoseDriver(t.gameObject,
            $"<XRController>{usage}/devicePosition",
            $"<XRController>{usage}/deviceRotation",
            $"<XRController>{usage}/trackingState");

        if (!t.Find(sphereName))
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Undo.RegisterCreatedObjectUndo(sphere, "VR setup");
            Object.DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.name = sphereName;
            sphere.transform.SetParent(t, false);
            sphere.transform.localScale = Vector3.one * SphereSize;
            sphere.GetComponent<Renderer>().sharedMaterial = ControllerMaterial(color);
        }
    }

    static void SetUpPoseDriver(GameObject go, string position, string rotation, string trackingState)
    {
        var tpd = go.GetComponent<TrackedPoseDriver>();
        if (!tpd) tpd = Undo.AddComponent<TrackedPoseDriver>(go);
        Undo.RecordObject(tpd, "VR setup");

        tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
        tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;

        var pos = new InputAction("Position", InputActionType.Value, expectedControlType: "Vector3");
        pos.AddBinding(position);
        var rot = new InputAction("Rotation", InputActionType.Value, expectedControlType: "Quaternion");
        rot.AddBinding(rotation);
        var state = new InputAction("Tracking State", InputActionType.Value, expectedControlType: "Integer");
        state.AddBinding(trackingState);

        tpd.positionInput = new InputActionProperty(pos);
        tpd.rotationInput = new InputActionProperty(rot);
        tpd.trackingStateInput = new InputActionProperty(state);
        EditorUtility.SetDirty(tpd);
    }

    static Material ControllerMaterial(Color color)
    {
        string path = MatDir + "/Controller.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            if (!AssetDatabase.IsValidFolder(MatDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/ChessMonTron")) AssetDatabase.CreateFolder("Assets", "ChessMonTron");
                AssetDatabase.CreateFolder("Assets/ChessMonTron", "Materials");
            }
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        Color baseCol = color * 0.3f; baseCol.a = 1f;
        mat.SetColor("_BaseColor", baseCol);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Transform Child(Transform parent, string name, Vector3 localPos)
    {
        Transform t = parent.Find(name);
        if (t) return t;
        t = new GameObject(name).transform;
        Undo.RegisterCreatedObjectUndo(t.gameObject, "VR setup");
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    // ================================================================== king body

    static bool IsKing(GameObject go)
    {
        string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
        if (!string.IsNullOrEmpty(path) && path.ToLowerInvariant().Contains("king")) return true;
        return go.name.ToLowerInvariant().Contains("king");
    }

    static bool HasKingBody(LightCycle player)
    {
        Transform body = player.transform.Find("Body");
        if (!body) return false;
        foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
            if (IsKing(t.gameObject)) return true;
        return false;
    }

    static GameObject FindKing(LightCycle player)
    {
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.transform.IsChildOf(player.transform)) continue;
            Transform top = null;
            for (Transform p = r.transform; p != null; p = p.parent)
                if (IsKing(p.gameObject)) top = p;
            if (top && !top.IsChildOf(player.transform)) return top.gameObject;
        }
        return null;
    }

    static void AttachAsBody(LightCycle player, GameObject king)
    {
        Transform oldBody = player.transform.Find("Body");

        var holder = new GameObject("Body");
        Undo.RegisterCreatedObjectUndo(holder, "VR setup");
        holder.transform.SetParent(player.transform, false);

        king.SetActive(true);
        Undo.SetTransformParent(king.transform, holder.transform, "VR setup");
        Undo.RecordObject(king.transform, "VR setup");
        king.transform.localPosition = Vector3.zero;
        foreach (var col in king.GetComponentsInChildren<Collider>(true)) Undo.DestroyObjectImmediate(col);

        Bounds b = WorldBounds(king);
        if (b.size.y > 1e-4f)
        {
            king.transform.localScale *= KingHeight / b.size.y;
            b = WorldBounds(king);
        }
        Vector3 pp = player.transform.position;
        king.transform.position += new Vector3(pp.x - b.center.x, pp.y - b.min.y, pp.z - b.center.z);

        if (oldBody) Undo.DestroyObjectImmediate(oldBody.gameObject);

        Undo.RecordObject(player, "VR setup");
        player.bodyVisual = holder;
        player.blinkRenderers = holder.GetComponentsInChildren<Renderer>(true);
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
