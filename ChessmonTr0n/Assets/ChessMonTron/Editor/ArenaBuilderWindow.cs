using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Menu: ChessMonTron > Arena Builder.
/// Builds a ready-to-play arena scene: chessboard, glowing edge, player + 4 NPC cycles,
/// trail material, camera rig, countdown + HUD text, Game Manager and bloom.
/// Safe to run again; materials are reused.
/// </summary>
public class ArenaBuilderWindow : EditorWindow
{
    const string Root = "Assets/ChessMonTron";
    const string MatDir = Root + "/Materials";
    const string SceneDir = Root + "/Scenes";
    const string ScenePath = SceneDir + "/Arena.unity";

    GameObject playerModel, npcModel;
    float playerModelHeight = 1.0f;
    float npcModelHeight = 1.6f;
    float cameraHeight = 1.3f;
    bool createNewScene = false;
    GameObject existingBoard;
    bool darkLighting = false;
    bool searchedForBoard;

    static readonly Color PlayerColor = new Color(0f, 0.85f, 1f);
    static readonly Color[] NpcColors =
    {
        new Color(1f, 0.45f, 0f),
        new Color(1f, 0.1f, 0.6f),
        new Color(1f, 0.9f, 0.1f),
        new Color(0.3f, 1f, 0.2f),
    };
    static readonly string[] NpcNames = { "NPC Orange", "NPC Pink", "NPC Yellow", "NPC Green" };

    [MenuItem("ChessMonTron/Arena Builder")]
    static void Open() => GetWindow<ArenaBuilderWindow>("Arena Builder");

    void OnFocus() { searchedForBoard = false; }

    /// <summary>Looks in the open scene for an object called "chessboard" (any case).</summary>
    static GameObject FindBoardInScene()
    {
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (r.gameObject.name.ToLowerInvariant().Replace(" ", "").Contains("chessboard"))
                return r.gameObject;
        return null;
    }

    void OnGUI()
    {
        if (!searchedForBoard && !existingBoard)
        {
            existingBoard = FindBoardInScene();
            searchedForBoard = true;
        }

        EditorGUILayout.LabelField("Board", EditorStyles.boldLabel);
        existingBoard = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Existing board",
            "Your chessboard plane in the open scene. Leave empty to generate a board."),
            existingBoard, typeof(GameObject), true);
        if (existingBoard)
            EditorGUILayout.HelpBox("Builds into the open scene and fits the play area to '" +
                                    existingBoard.name + "'.", MessageType.Info);
        darkLighting = EditorGUILayout.Toggle(new GUIContent("Dark neon lighting",
            "Black background, dim light and bloom so the trails glow."), darkLighting);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Models (optional: glowing cubes are used if empty)", EditorStyles.boldLabel);
        playerModel = (GameObject)EditorGUILayout.ObjectField("Player model", playerModel, typeof(GameObject), false);
        playerModelHeight = EditorGUILayout.FloatField("Player model height", playerModelHeight);
        npcModel = (GameObject)EditorGUILayout.ObjectField("NPC model", npcModel, typeof(GameObject), false);
        npcModelHeight = EditorGUILayout.FloatField("NPC model height", npcModelHeight);

        EditorGUILayout.Space();
        cameraHeight = EditorGUILayout.FloatField("Camera height", cameraHeight);
        using (new EditorGUI.DisabledScope(existingBoard != null))
            createNewScene = EditorGUILayout.Toggle(new GUIContent("Create new scene",
                "Builds into a fresh scene saved as " + ScenePath + ". Off = build into the open scene."),
                createNewScene && existingBoard == null);

        EditorGUILayout.Space();
        if (GUILayout.Button("Build Arena Scene", GUILayout.Height(32))) Build();
    }

    void Build()
    {
        Renderer boardRenderer = existingBoard ? existingBoard.GetComponentInChildren<Renderer>() : null;
        if (existingBoard && !boardRenderer)
        {
            EditorUtility.DisplayDialog("Arena Builder", "'" + existingBoard.name + "' has no renderer to measure.", "OK");
            return;
        }

        // A default Unity Plane is only 10 x 10 - far too small to drive around at speed.
        if (boardRenderer)
        {
            Vector3 size = boardRenderer.bounds.size;
            float width = Mathf.Min(size.x, size.z);
            if (width < 40f)
            {
                int choice = EditorUtility.DisplayDialogComplex("Arena Builder",
                    $"'{existingBoard.name}' is only {width:0.#} x {width:0.#} units. Cycles start at 8 units/sec " +
                    "and reach 30, so they'd cross it in about a second.\n\nScale it up to 80 x 80?",
                    "Scale to 80 x 80", "Cancel", "Keep size");
                if (choice == 1) return;
                if (choice == 0)
                {
                    Undo.RecordObject(existingBoard.transform, "Scale board");
                    existingBoard.transform.localScale *= 80f / width;
                }
            }
        }

        if (createNewScene && !existingBoard)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }

        EnsureFolder(MatDir);
        EnsureFolder(SceneDir);
        var created = new List<GameObject>();

        // ---------------------------------------------------------------- materials
        Material lightSq = LitMaterial("Board Light", new Color(0.16f, 0.17f, 0.21f), Color.black);
        Material darkSq = LitMaterial("Board Dark", new Color(0.02f, 0.02f, 0.03f), Color.black);
        Material edgeMat = LitMaterial("Board Edge", Color.black, new Color(0.6f, 0.9f, 1f) * 3f);
        Material trailMat = TrailMaterial();

        // ---------------------------------------------------------------- arena
        var arenaGO = new GameObject("Arena");
        created.Add(arenaGO);
        var arena = arenaGO.AddComponent<Arena>();
        if (boardRenderer)
        {
            arena.FitToBoard(boardRenderer);
        }
        else
        {
            arena.lightSquare = lightSq;
            arena.darkSquare = darkSq;
            arena.BuildBoard();
        }
        BuildEdge(arenaGO.transform, arena.HalfSize, edgeMat);

        // ---------------------------------------------------------------- cycles
        float h = arena.HalfSize;
        Vector3 c = arenaGO.transform.position;
        LightCycle player = MakeCycle("Player", PlayerColor, c + new Vector3(0f, 0f, -h * 0.75f), 0,
                                      trailMat, playerModel, playerModelHeight, true);
        created.Add(player.gameObject);

        var npcs = new List<LightCycle>();
        float[] xs = { -0.75f, -0.25f, 0.25f, 0.75f };
        for (int i = 0; i < 4; i++)
        {
            var npc = MakeCycle(NpcNames[i], NpcColors[i], c + new Vector3(xs[i] * h, 0f, h * 0.75f), 2,
                                trailMat, npcModel, npcModelHeight, false);
            npcs.Add(npc);
            created.Add(npc.gameObject);
        }

        // ---------------------------------------------------------------- camera rig
        Camera cam = Camera.main;
        if (!cam) cam = FindFirstObjectByType<Camera>();
        if (!cam)
        {
            cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            created.Add(cam.gameObject);
        }

        Transform rig = new GameObject("Camera Rig").transform;
        rig.SetParent(player.transform, false);
        rig.localPosition = new Vector3(0f, cameraHeight, 0f);

        cam.transform.SetParent(rig, false);
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        if (darkLighting || !existingBoard)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 300f;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        // ---------------------------------------------------------------- text
        TextMeshPro status = MakeText("Status Text", rig, new Vector3(0f, 0.3f, 3f), 8f, Color.white);
        TextMeshPro hudText = MakeText("HUD Text", rig, new Vector3(0f, -0.55f, 2.5f), 2.2f, PlayerColor);
        var hud = hudText.gameObject.AddComponent<PlayerHud>();
        hud.player = player;
        hud.label = hudText;

        // ---------------------------------------------------------------- game manager
        var gmGO = new GameObject("Game Manager");
        created.Add(gmGO);
        var gm = gmGO.AddComponent<GameManager>();
        gm.player = player;
        gm.npcs = npcs;
        gm.statusLabel = status;

        // ---------------------------------------------------------------- lighting + bloom
        if (darkLighting || !existingBoard)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.12f, 0.15f);
            var sun = FindFirstObjectByType<Light>();
            if (sun && sun.type == LightType.Directional) sun.intensity = 0.4f;
        }

        var volGO = new GameObject("Global Volume");
        created.Add(volGO);
        var vol = volGO.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = BloomProfile();

        // ---------------------------------------------------------------- VR rig (same layout as an XR Origin)
        var vrLog = new System.Text.StringBuilder();
        VrSetup.EnableControllerProfiles(vrLog);
        VrSetup.BuildRig(player, vrLog);

        // ---------------------------------------------------------------- finish
        foreach (var go in created) Undo.RegisterCreatedObjectUndo(go, "Build Arena");
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        if (createNewScene && !existingBoard)
        {
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
        }

        Selection.activeGameObject = gmGO;
        Debug.Log("ChessMonTron: arena built. Press Play; turn with A/D (or the left thumbstick in VR).");
    }

    // ==================================================================== helpers

    static LightCycle MakeCycle(string name, Color color, Vector3 pos, int heading, Material trailMat,
                                GameObject model, float modelHeight, bool isPlayer)
    {
        var go = new GameObject(name);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, heading * 90f, 0f));

        var cycle = go.AddComponent<LightCycle>();
        cycle.displayName = name;
        cycle.isPlayer = isPlayer;
        Color glow = color * 2f; glow.a = 1f;
        cycle.trailColor = glow;
        cycle.trailMaterial = trailMat;

        GameObject body = model ? InstantiateModel(model, modelHeight) : MakeCubeBody(name, color);
        body.name = "Body";
        body.transform.SetParent(go.transform, false);
        cycle.bodyVisual = body;
        cycle.blinkRenderers = body.GetComponentsInChildren<Renderer>();

        if (isPlayer) go.AddComponent<PlayerTurnInput>();
        else go.AddComponent<NpcCycleAI>();
        return cycle;
    }

    static GameObject MakeCubeBody(string name, Color color)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(cube.GetComponent<Collider>());
        cube.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        cube.transform.localScale = new Vector3(0.6f, 0.8f, 2f);
        cube.GetComponent<Renderer>().sharedMaterial = LitMaterial("Body " + name, color * 0.2f, color * 2f);
        return cube;
    }

    /// <summary>Instantiates a model, scales it to the target height and stands it on the ground, centred.</summary>
    static GameObject InstantiateModel(GameObject model, float targetHeight)
    {
        var holder = new GameObject("Body");
        var inst = PrefabUtility.InstantiatePrefab(model) as GameObject;
        if (!inst) inst = Instantiate(model);
        inst.transform.SetParent(holder.transform, false);
        inst.transform.localPosition = Vector3.zero;

        foreach (var col in inst.GetComponentsInChildren<Collider>()) DestroyImmediate(col);

        Bounds b = WorldBounds(inst);
        if (b.size.y > 1e-4f)
        {
            inst.transform.localScale *= targetHeight / b.size.y;
            b = WorldBounds(inst);
        }
        inst.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
        return holder;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void BuildEdge(Transform parent, float half, Material mat)
    {
        var root = new GameObject("Edge").transform;
        root.SetParent(parent, false);
        float len = half * 2f + 0.3f, t = 0.15f;
        Vector3[] pos = { new Vector3(0, t / 2, half), new Vector3(0, t / 2, -half), new Vector3(half, t / 2, 0), new Vector3(-half, t / 2, 0) };
        Vector3[] scl = { new Vector3(len, t, t), new Vector3(len, t, t), new Vector3(t, t, len), new Vector3(t, t, len) };
        for (int i = 0; i < 4; i++)
        {
            var e = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(e.GetComponent<Collider>());
            e.name = "Edge " + i;
            e.transform.SetParent(root, false);
            e.transform.localPosition = pos[i];
            e.transform.localScale = scl[i];
            e.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }

    static TextMeshPro MakeText(string name, Transform parent, Vector3 localPos, float size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = "";
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.rectTransform.sizeDelta = new Vector2(8f, 2f);
        return tmp;
    }

    static Material LitMaterial(string name, Color baseColor, Color emission)
    {
        string path = $"{MatDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Smoothness", 0.75f);
        if (emission.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Additive, transparent, vertex-coloured material for the trail walls.</summary>
    static Material TrailMaterial()
    {
        string path = MatDir + "/Trail.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!sh) sh = Shader.Find("Sprites/Default");
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);   // transparent
        mat.SetFloat("_Blend", 2f);     // additive
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", (float)CullMode.Back); // the mesh already has both faces
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static VolumeProfile BloomProfile()
    {
        string path = Root + "/Arena Volume Profile.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile) return profile;

        profile = CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        var bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(1.2f);
        bloom.threshold.Override(1f);
        bloom.scatter.Override(0.6f);
        AssetDatabase.AddObjectToAsset(bloom, profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    static void AddSceneToBuild(string path)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == path)) return;
        scenes.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
