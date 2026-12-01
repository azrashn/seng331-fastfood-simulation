// Builds the playback scene and prefabs from code (issue #4).
// Menu: Fastfood > Build Scene.  Batch: -executeMethod SceneBuilder.Build
// Rerunning overwrites Assets/Scenes/Main.unity and the prefabs.
// No simulation logic lives in Unity (see docs/PLAN.md §4); Playback only replays events.csv.

using System.IO;
using Fastfood.Playback;
using Fastfood.Hud;
using Fastfood.View;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SceneBuilder
{
    const string ArtDir = "Assets/Art";
    const string PrefabDir = "Assets/Prefabs";
    const string ScenePath = "Assets/Scenes/Main.unity";

    // Colors from docs/PLAN.md §4
    static readonly Color WalkBlue = new Color(0.20f, 0.45f, 0.85f);
    static readonly Color DriveOrange = new Color(0.95f, 0.55f, 0.15f);
    static readonly Color ServerIdle = new Color(0.60f, 0.60f, 0.60f);
    static readonly Color Marker = new Color(0.30f, 0.30f, 0.30f);
    static readonly Color Background = new Color(0.96f, 0.95f, 0.92f);
    static readonly Color LaneColor = new Color(0.88f, 0.86f, 0.82f);

    public const int MaxOrderTakers = 4; // factor levels 2, 3, 4
    const int OrderQueueSlots = 11;
    const int ChannelQueueSlots = 10; // overflow beyond this is shown as "+N" (#6)
    const float SlotSpacing = 0.55f;

    [MenuItem("Fastfood/Build Scene")]
    public static void Build()
    {
        Directory.CreateDirectory(ArtDir);
        Directory.CreateDirectory(PrefabDir);
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));

        Sprite circle = MakeSprite("Circle", true);
        Sprite square = MakeSprite("Square", false);
        Material unlit = AssetDatabase.LoadAssetAtPath<Material>(
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");

        GameObject walkPrefab = SavePrefab("WalkCustomer", circle, WalkBlue, new Vector3(0.4f, 0.4f, 1), unlit, 3, typeof(CustomerAgent));
        GameObject carPrefab = SavePrefab("DriveCar", square, DriveOrange, new Vector3(0.5f, 0.32f, 1), unlit, 3, typeof(CustomerAgent));
        GameObject serverPrefab = SavePrefab("Server", square, ServerIdle, new Vector3(0.8f, 0.8f, 1), unlit, 1, typeof(ServerStation));

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6.4f; // fits x = ±11 at 16:9
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Background;
        camGo.transform.position = new Vector3(0, 0, -10);

        var layout = new GameObject("Layout").transform;

        // Entrances
        var entrances = Group("Entrances", layout);
        var walkDoor = MarkerAt("WalkDoor", entrances, new Vector2(-9.5f, 2.6f), square, unlit, "Walk-in kapısı");
        var driveEntry = MarkerAt("DriveEntry", entrances, new Vector2(-9.5f, -2.6f), square, unlit, "Drive yolu");

        // Shared order queue: Slot_00 is the head (next to the counters), slots extend left.
        var orderQueue = Group("OrderQueue", layout);
        var orderLane = Lane(orderQueue, new Vector2(-3.4f, 0f), OrderQueueSlots, square, unlit, 0.6f);
        Label("Sipariş kuyruğu", orderQueue, new Vector2(-6.2f, 0.7f));

        // Order takers: index = server_id in events.csv. The 4th is enabled only for ot4 scenarios.
        var orderTakers = Group("OrderTakers", layout);
        float[] otY = { 1.8f, 0.6f, -0.6f, -1.8f };
        var orderStations = new ServerStation[MaxOrderTakers];
        for (int i = 0; i < MaxOrderTakers; i++)
        {
            var s = Server(serverPrefab, $"OrderTaker_{i}", orderTakers, new Vector2(-1.8f, otY[i]));
            s.SetActive(i < 3);
            orderStations[i] = s.GetComponent<ServerStation>();
        }
        Label("Sipariş kasaları", orderTakers, new Vector2(-1.8f, 2.7f));

        // Channel queues: Slot_00 is the head (next to the workers), slots extend left.
        var walkQueue = Group("WalkQueue", layout);
        var walkLane = Lane(walkQueue, new Vector2(4.6f, 2.6f), ChannelQueueSlots, square, unlit, 0.6f);
        Label("Walk-in tezgâh kuyruğu", walkQueue, new Vector2(2.0f, 3.3f));

        var driveQueue = Group("DriveQueue", layout);
        var driveLane = Lane(driveQueue, new Vector2(4.6f, -2.6f), ChannelQueueSlots, square, unlit, -0.6f);
        Label("Drive pencere kuyruğu", driveQueue, new Vector2(2.0f, -3.3f));

        var walkServers = Group("WalkServers", layout);
        var walkStations = new[]
        {
            Server(serverPrefab, "WalkServer_0", walkServers, new Vector2(6.2f, 3.2f)).GetComponent<ServerStation>(),
            Server(serverPrefab, "WalkServer_1", walkServers, new Vector2(6.2f, 2.0f)).GetComponent<ServerStation>(),
        };
        Label("Walk-in çalışanlar", walkServers, new Vector2(6.2f, 4.1f));

        var driveServers = Group("DriveServers", layout);
        var driveStations = new[]
        {
            Server(serverPrefab, "DriveServer_0", driveServers, new Vector2(6.2f, -2.0f)).GetComponent<ServerStation>(),
            Server(serverPrefab, "DriveServer_1", driveServers, new Vector2(6.2f, -3.2f)).GetComponent<ServerStation>(),
        };
        Label("Drive çalışanlar", driveServers, new Vector2(6.2f, -4.1f));

        var exits = Group("Exits", layout);
        var walkExit = MarkerAt("WalkExit", exits, new Vector2(9.5f, 2.6f), square, unlit, "Çıkış");
        var driveExit = MarkerAt("DriveExit", exits, new Vector2(9.5f, -2.6f), square, unlit, "Çıkış");

        // Spawn parent for customers created at playback time.
        var customers = new GameObject("Customers").transform;

        // Playback: clock + event player (+ console log, #5) + what is drawn on screen (#6).
        var playback = new GameObject("Playback");
        var clock = playback.AddComponent<SimClock>();
        var player = playback.AddComponent<EventPlayer>();
        playback.AddComponent<EventConsoleLogger>();
        var view = playback.AddComponent<PlaybackView>();
        view.Configure(player, customers,
            walkPrefab.GetComponent<CustomerAgent>(), carPrefab.GetComponent<CustomerAgent>(),
            walkDoor, driveEntry, walkExit, driveExit,
            orderLane, walkLane, driveLane,
            orderStations, walkStations, driveStations);
        EditorUtility.SetDirty(view);

        BuildHud(player, clock, view);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log($"SceneBuilder: wrote {ScenePath} (walk={walkPrefab.name}, car={carPrefab.name})");
    }


    // HUD (#7): status panel top-left, playback buttons bottom-centre, EventSystem for clicks.
    static void BuildHud(EventPlayer player, SimClock clock, PlaybackView view)
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasGo = new GameObject("HUD", typeof(RectTransform));
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // Status panel
        var panel = UiRect("StatusPanel", canvasGo.transform, new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(0, 1), new Vector2(20, -20), new Vector2(800, 136));
        panel.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.88f);
        var status = UiText("Status", panel, font, 22, TextAnchor.UpperLeft, "");
        var statusRect = status.rectTransform;
        statusRect.anchorMin = Vector2.zero;
        statusRect.anchorMax = Vector2.one;
        statusRect.offsetMin = new Vector2(14, 10);
        statusRect.offsetMax = new Vector2(-14, -10);
        status.lineSpacing = 1.15f;

        // Controls
        var bar = UiRect("Controls", canvasGo.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
            new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(760, 52));
        var layout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;

        var play = UiButton("Play", bar, font, "Oynat", 150, out var playLabel);
        var speeds = new Button[SimClock.SpeedPresets.Length];
        for (int i = 0; i < speeds.Length; i++)
            speeds[i] = UiButton($"Speed_{i}", bar, font, HudController.FormatSpeed(SimClock.SpeedPresets[i]), 80, out _);
        var restart = UiButton("Restart", bar, font, "Baştan başlat", 190, out _);

        var hud = canvasGo.AddComponent<HudController>();
        hud.Configure(player, clock, view, status, play, playLabel, restart, speeds);
        EditorUtility.SetDirty(hud);

        // Scenario dropdown (#8), top-right; options are filled at runtime from StreamingAssets.
        var dropdown = ScenarioDropdown(canvasGo.transform, font);
        var selector = canvasGo.AddComponent<ScenarioSelector>();
        selector.Configure(player, clock, dropdown);
        EditorUtility.SetDirty(selector);

        var eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<InputSystemUIInputModule>();
    }

    // uGUI's default dropdown, resized for the 1920×1080 reference canvas.
    static Dropdown ScenarioDropdown(Transform parent, Font font)
    {
        const float itemHeight = 44f;
        var res = new DefaultControls.Resources
        {
            standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
            dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
            checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
            mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd"),
        };
        var go = DefaultControls.CreateDropdown(res);
        go.name = "ScenarioDropdown";
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
        rt.anchoredPosition = new Vector2(-20, -20);
        rt.sizeDelta = new Vector2(460, 52);

        foreach (var t in go.GetComponentsInChildren<Text>(true))
        {
            t.font = font;
            t.fontSize = 22;
            t.color = new Color(0.15f, 0.15f, 0.15f);
        }

        var template = (RectTransform)go.transform.Find("Template");
        template.sizeDelta = new Vector2(0, itemHeight * 7 + 8);
        var content = (RectTransform)template.Find("Viewport/Content");
        content.sizeDelta = new Vector2(0, itemHeight);
        var item = (RectTransform)content.Find("Item");
        item.sizeDelta = new Vector2(0, itemHeight);
        var scrollbar = (RectTransform)template.Find("Scrollbar");
        scrollbar.sizeDelta = new Vector2(16, 0);
        var arrow = (RectTransform)go.transform.Find("Arrow");
        arrow.sizeDelta = new Vector2(28, 28);
        arrow.anchoredPosition = new Vector2(-22, 0);

        var dropdown = go.GetComponent<Dropdown>();
        dropdown.ClearOptions(); // drop uGUI's "Option A/B/C"; ScenarioSelector fills it at runtime
        return dropdown;
    }

    static RectTransform UiRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 position, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    static Text UiText(string name, Transform parent, Font font, int size, TextAnchor align, string text)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = new Color(0.15f, 0.15f, 0.15f);
        t.text = text;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static Button UiButton(string name, Transform parent, Font font, string label, float width, out Text text)
    {
        var rt = UiRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 52));
        var image = rt.gameObject.AddComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.9f);
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        text = UiText("Label", rt, font, 22, TextAnchor.MiddleCenter, label);
        var trt = text.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
        return button;
    }

    // Slots + lane strip + QueueLane with a "+N" overflow label above/below the tail.
    static QueueLane Lane(Transform group, Vector2 head, int count, Sprite sprite, Material mat, float labelOffsetY)
    {
        Slots(group, head, Vector2.left, count, sprite, mat);
        var lane = group.gameObject.AddComponent<QueueLane>();
        Vector2 tail = head + Vector2.left * (SlotSpacing * (count - 1));
        var label = Label("+0", group, tail + new Vector2(0, labelOffsetY));
        label.gameObject.name = "Overflow";
        label.fontStyle = FontStyle.Bold;
        label.color = new Color(0.55f, 0.15f, 0.15f);
        label.gameObject.SetActive(false);
        lane.SetOverflowLabel(label);
        return lane;
    }

    static Sprite MakeSprite(string name, bool round)
    {
        string path = $"{ArtDir}/{name}.png";
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float r = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float a = round ? Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy)) : 1f;
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spritePixelsPerUnit = size;
        importer.filterMode = FilterMode.Bilinear;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static GameObject SavePrefab(string name, Sprite sprite, Color color, Vector3 scale, Material mat, int order, System.Type component)
    {
        var go = new GameObject(name);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        if (mat != null) sr.sharedMaterial = mat;
        go.transform.localScale = scale;
        go.AddComponent(component);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static GameObject Server(GameObject prefab, string name, Transform parent, Vector2 pos)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.position = pos;
        return go;
    }

    // Empty slot points (QueueLane uses them in #6) plus a faint lane strip so the queue is visible.
    static void Slots(Transform parent, Vector2 head, Vector2 dir, int count, Sprite sprite, Material mat)
    {
        for (int i = 0; i < count; i++)
        {
            var s = new GameObject($"Slot_{i:00}").transform;
            s.SetParent(parent, false);
            s.position = head + dir * (SlotSpacing * i);
        }
        float length = SlotSpacing * (count - 1) + 0.7f;
        var lane = new GameObject("Lane");
        lane.transform.SetParent(parent, false);
        lane.transform.position = head + dir * (SlotSpacing * (count - 1) / 2f);
        lane.transform.localScale = new Vector3(Mathf.Abs(dir.x) > 0 ? length : 0.7f, Mathf.Abs(dir.x) > 0 ? 0.7f : length, 1);
        var sr = lane.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = LaneColor;
        sr.sortingOrder = 0;
        if (mat != null) sr.sharedMaterial = mat;
    }

    static Transform MarkerAt(string name, Transform parent, Vector2 pos, Sprite sprite, Material mat, string label)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(0.3f, 1.2f, 1);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = Marker;
        if (mat != null) sr.sharedMaterial = mat;
        Label(label, parent, pos + new Vector2(0, 0.95f));
        return go.transform;
    }

    static TextMesh Label(string text, Transform parent, Vector2 pos)
    {
        var go = new GameObject($"Label ({text})");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0);
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        tm.fontSize = 48;
        tm.characterSize = 0.06f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = new Color(0.15f, 0.15f, 0.15f);
        return tm;
    }
}
