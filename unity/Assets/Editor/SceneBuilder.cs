// Builds the playback scene and prefabs from code (issue #4).
// Menu: Fastfood > Build Scene.  Batch: -executeMethod SceneBuilder.Build
// Rerunning overwrites Assets/Scenes/Main.unity and the prefabs.
// No simulation logic lives in Unity (see docs/PLAN.md §4); Playback only replays events.csv.

using System.IO;
using Fastfood.Playback;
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
    const int OrderQueueSlots = 12;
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

        GameObject walkPrefab = SavePrefab("WalkCustomer", circle, WalkBlue, new Vector3(0.4f, 0.4f, 1), unlit, 2);
        GameObject carPrefab = SavePrefab("DriveCar", square, DriveOrange, new Vector3(0.7f, 0.4f, 1), unlit, 2);
        GameObject serverPrefab = SavePrefab("Server", square, ServerIdle, new Vector3(0.8f, 0.8f, 1), unlit, 1);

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
        MarkerAt("WalkDoor", entrances, new Vector2(-9.5f, 2.6f), square, unlit, "Walk-in kapısı");
        MarkerAt("DriveEntry", entrances, new Vector2(-9.5f, -2.6f), square, unlit, "Drive yolu");

        // Shared order queue: Slot_00 is the head (next to the counters), slots extend left.
        var orderQueue = Group("OrderQueue", layout);
        Slots(orderQueue, new Vector2(-3.2f, 0f), Vector2.left, OrderQueueSlots, square, unlit);
        Label("Sipariş kuyruğu", orderQueue, new Vector2(-6.2f, 0.7f));

        // Order takers: index = server_id in events.csv. The 4th is enabled only for ot4 scenarios.
        var orderTakers = Group("OrderTakers", layout);
        float[] otY = { 1.8f, 0.6f, -0.6f, -1.8f };
        for (int i = 0; i < MaxOrderTakers; i++)
        {
            var s = Server(serverPrefab, $"OrderTaker_{i}", orderTakers, new Vector2(-1.8f, otY[i]));
            s.SetActive(i < 3);
        }
        Label("Sipariş kasaları", orderTakers, new Vector2(-1.8f, 2.7f));

        // Channel queues: Slot_00 is the head (next to the workers), slots extend left.
        var walkQueue = Group("WalkQueue", layout);
        Slots(walkQueue, new Vector2(4.6f, 2.6f), Vector2.left, ChannelQueueSlots, square, unlit);
        Label("Walk-in tezgâh kuyruğu", walkQueue, new Vector2(2.0f, 3.3f));

        var driveQueue = Group("DriveQueue", layout);
        Slots(driveQueue, new Vector2(4.6f, -2.6f), Vector2.left, ChannelQueueSlots, square, unlit);
        Label("Drive pencere kuyruğu", driveQueue, new Vector2(2.0f, -3.3f));

        var walkServers = Group("WalkServers", layout);
        Server(serverPrefab, "WalkServer_0", walkServers, new Vector2(6.2f, 3.2f));
        Server(serverPrefab, "WalkServer_1", walkServers, new Vector2(6.2f, 2.0f));
        Label("Walk-in çalışanlar", walkServers, new Vector2(6.2f, 4.1f));

        var driveServers = Group("DriveServers", layout);
        Server(serverPrefab, "DriveServer_0", driveServers, new Vector2(6.2f, -2.0f));
        Server(serverPrefab, "DriveServer_1", driveServers, new Vector2(6.2f, -3.2f));
        Label("Drive çalışanlar", driveServers, new Vector2(6.2f, -4.1f));

        var exits = Group("Exits", layout);
        MarkerAt("WalkExit", exits, new Vector2(9.5f, 2.6f), square, unlit, "Çıkış");
        MarkerAt("DriveExit", exits, new Vector2(9.5f, -2.6f), square, unlit, "Çıkış");

        // Spawn parent for customers created at playback time.
        new GameObject("Customers");

        // Playback: clock + event player (+ console log for checking, #5).
        var playback = new GameObject("Playback");
        playback.AddComponent<SimClock>();
        playback.AddComponent<EventPlayer>();
        playback.AddComponent<EventConsoleLogger>();

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log($"SceneBuilder: wrote {ScenePath} (walk={walkPrefab.name}, car={carPrefab.name})");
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

    static GameObject SavePrefab(string name, Sprite sprite, Color color, Vector3 scale, Material mat, int order)
    {
        var go = new GameObject(name);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        if (mat != null) sr.sharedMaterial = mat;
        go.transform.localScale = scale;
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

    static void MarkerAt(string name, Transform parent, Vector2 pos, Sprite sprite, Material mat, string label)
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
    }

    static void Label(string text, Transform parent, Vector2 pos)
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
    }
}
