using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Dünyanın genel ve oyun-kamerası açılarından ekran görüntülerini alır (tasarım incelemesi için).
/// Batch: Unity.exe -batchmode -projectPath . -executeMethod WorldCapture.Batch -captureOut klasör
/// </summary>
public static class WorldCapture
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Cloud Harvest/World/Capture Review Screenshots")]
    static void Menu()
    {
        string dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "WorldCapture");
        Capture(dir);
        EditorUtility.RevealInFinder(dir);
    }

    public static void Batch()
    {
        string dir = Arg("-captureOut") ?? Path.Combine(Directory.GetCurrentDirectory(), "Temp", "WorldCapture");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Capture(dir);
        EditorApplication.Exit(0);
    }

    public static string Arg(string key)
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == key) return args[i + 1];
        return null;
    }

    public static void Capture(string dir)
    {
        Directory.CreateDirectory(dir);
        Scene scene = SceneManager.GetActiveScene();
        var report = new StringBuilder();
        var islands = new List<(string name, Bounds b)>();
        Bounds? world = null;

        foreach (var root in scene.GetRootGameObjects())
        {
            Bounds? b = BoundsOf(root);
            report.AppendLine($"ROOT {root.name} active={root.activeSelf} pos={root.transform.position} children={root.transform.childCount} " +
                              (b.HasValue ? $"min={b.Value.min} max={b.Value.max}" : "no-renderers"));
            foreach (Transform c in root.transform)
                report.AppendLine($"    {c.name} active={c.gameObject.activeSelf} children={c.childCount}");
            if (!b.HasValue || !root.activeInHierarchy) continue;
            bool isIsland = root.name.Contains("Island") || root.name.Contains("Area");
            if (isIsland) islands.Add((root.name, b.Value));
            if (isIsland || root.name.StartsWith("Water") || root.name.StartsWith("Bridge"))
            {
                if (world == null) world = b.Value;
                else { var w = world.Value; w.Encapsulate(b.Value); world = w; }
            }
        }

        report.AppendLine($"AMBIENT mode={RenderSettings.ambientMode} sky={RenderSettings.ambientSkyColor} eq={RenderSettings.ambientEquatorColor} " +
                          $"ground={RenderSettings.ambientGroundColor} intensity={RenderSettings.ambientIntensity}");
        report.AppendLine($"FOG on={RenderSettings.fog} color={RenderSettings.fogColor} mode={RenderSettings.fogMode} density={RenderSettings.fogDensity} " +
                          $"start={RenderSettings.fogStartDistance} end={RenderSettings.fogEndDistance}");
        report.AppendLine($"SKYBOX {(RenderSettings.skybox ? RenderSettings.skybox.name + " / " + RenderSettings.skybox.shader.name : "none")}");
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            report.AppendLine($"LIGHT {l.name} type={l.type} color={l.color} intensity={l.intensity} rot={l.transform.eulerAngles} shadows={l.shadows} active={l.gameObject.activeInHierarchy}");
        foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            report.AppendLine($"VOLUME {v.name} global={v.isGlobal} profile={(v.sharedProfile ? AssetDatabase.GetAssetPath(v.sharedProfile) : "none")}");
        var player = GameObject.Find("Player");
        if (player) report.AppendLine($"PLAYER pos={player.transform.position}");
        var mainCam = Camera.main;
        if (mainCam) report.AppendLine($"CAMERA pos={mainCam.transform.position} rot={mainCam.transform.eulerAngles} fov={mainCam.fieldOfView} bg={mainCam.backgroundColor} clear={mainCam.clearFlags}");

        var camGo = new GameObject("__WorldCaptureCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>();
        if (mainCam) cam.CopyFrom(mainCam);
        cam.farClipPlane = 2000f;

        if (world.HasValue)
        {
            Bounds w = world.Value;
            report.AppendLine($"WORLD min={w.min} max={w.max}");
            float span = Mathf.Max(w.size.x, w.size.z);
            // Kuş bakışı (ortografik)
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(w.size.z, w.size.x * 9f / 16f) * 0.52f;
            Shoot(cam, new Vector3(w.center.x, 300f, w.center.z), Quaternion.Euler(90f, 0f, 0f), Path.Combine(dir, "00_top.png"));
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            Vector3 c = new Vector3(w.center.x, 0f, w.center.z);
            Shoot(cam, c + new Vector3(0f, span * 0.75f, -span * 0.95f), c, Path.Combine(dir, "01_overview_south.png"));
            Shoot(cam, c + new Vector3(span * 0.8f, span * 0.6f, -span * 0.6f), c, Path.Combine(dir, "02_overview_southeast.png"));
        }

        int n = 10;
        foreach (var (name, b) in islands)
        {
            float span = Mathf.Max(b.size.x, b.size.z, 12f);
            Vector3 c = new Vector3(b.center.x, 0f, b.center.z);
            cam.fieldOfView = 40f;
            Shoot(cam, c + new Vector3(span * 0.25f, span * 0.8f, -span * 1.05f), c, Path.Combine(dir, $"{n}_{name}_wide.png"));
            // Oyun kamerası: takip ofseti (0,5,-5), FOV 65 — ada merkezinde ve güney kıyısında
            cam.fieldOfView = 65f;
            Vector3 p = new Vector3(b.center.x, 1f, b.center.z);
            Shoot(cam, p + new Vector3(0f, 5f, -5f), Quaternion.Euler(45f, 0f, 0f), Path.Combine(dir, $"{n}_{name}_game_center.png"));
            Vector3 edge = new Vector3(b.center.x, 1f, b.min.z + b.size.z * 0.15f);
            Shoot(cam, edge + new Vector3(0f, 5f, -5f), Quaternion.Euler(45f, 0f, 0f), Path.Combine(dir, $"{n}_{name}_game_south.png"));
            Vector3 northEdge = new Vector3(b.center.x, 1f, b.max.z - b.size.z * 0.12f);
            Shoot(cam, northEdge + new Vector3(0f, 5f, -5f), Quaternion.Euler(45f, 0f, 0f), Path.Combine(dir, $"{n}_{name}_game_north.png"));
            n++;
        }
        if (player)
        {
            cam.fieldOfView = 65f;
            Shoot(cam, player.transform.position + new Vector3(0f, 5f, -5f), Quaternion.Euler(45f, 0f, 0f), Path.Combine(dir, "05_player_view.png"));
        }

        Object.DestroyImmediate(camGo);
        File.WriteAllText(Path.Combine(dir, "report.txt"), report.ToString());
        Debug.Log("[WorldCapture] " + dir);
    }

    static Bounds? BoundsOf(GameObject go)
    {
        Bounds? result = null;
        foreach (var r in go.GetComponentsInChildren<Renderer>(false))
        {
            if (r is ParticleSystemRenderer) continue;
            if (result == null) result = r.bounds;
            else { var b = result.Value; b.Encapsulate(r.bounds); result = b; }
        }
        return result;
    }

    static void Shoot(Camera cam, Vector3 pos, Vector3 lookAt, string file) =>
        Shoot(cam, pos, Quaternion.LookRotation(lookAt - pos, Vector3.up), file);

    public static void Shoot(Camera cam, Vector3 pos, Quaternion rot, string file, int w = 1600, int h = 900)
    {
        cam.transform.SetPositionAndRotation(pos, rot);
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }
}
