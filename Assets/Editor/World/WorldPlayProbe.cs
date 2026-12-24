using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Play modunda otomatik yürüme testi (gerçek Player + CharacterController ile):
///  1) Başlangıç noktasından serbest yürüyüş ve Kamp -> Merkez köprüsünden gidiş-dönüş.
///  2) Kenar taraması: her adanın kenar karolarına ışınlanıp dışarı doğru yürür; karakter hiçbir yerde düşmemeli,
///     köprü/iskele açıklıklarından ise geçebilmeli.
/// Batch: Unity.exe -batchmode -projectPath . -executeMethod WorldPlayProbe.Batch -captureOut klasör [-noScenery] [-edgeStep 4]
/// (-noScenery: World_Scenery kapatılarak aynı test; karşılaştırma içindir.)
/// </summary>
public static class WorldPlayProbe
{
    const string ActiveKey = "CloudHarvest.PlayProbe.Active";
    const string DirKey = "CloudHarvest.PlayProbe.Dir";
    const string NoSceneryKey = "CloudHarvest.PlayProbe.NoScenery";
    const string StepKey = "CloudHarvest.PlayProbe.EdgeStep";
    const string SceneryRoot = "World_Scenery";

    static Player player;
    static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
    static StringBuilder report;
    static bool failed, started;
    static string dir;
    static float baseY, wallStart;
    static int waitFrames;

    // son yürüyüşün ölçümleri
    static float minY, maxY;
    static string lowInfo, highInfo;

    [MenuItem("Cloud Harvest/World/Run Walk Test (Play Mode)")]
    static void Menu()
    {
        if (EditorApplication.isPlaying) return;
        Arm(Path.Combine(Directory.GetCurrentDirectory(), "Temp", "WorldProbe"), false, 4);
        EditorApplication.EnterPlaymode();
    }

    public static void Batch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        bool noScenery = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noScenery") >= 0;
        int step = int.TryParse(WorldCapture.Arg("-edgeStep"), out int s) ? Mathf.Max(1, s) : 4;
        Arm(WorldCapture.Arg("-captureOut") ?? Path.Combine(Directory.GetCurrentDirectory(), "Temp", "WorldProbe"), noScenery, step);
        EditorApplication.EnterPlaymode();
    }

    static void Arm(string outDir, bool noScenery, int edgeStep)
    {
        SessionState.SetBool(ActiveKey, true);
        SessionState.SetString(DirKey, outDir);
        SessionState.SetBool(NoSceneryKey, noScenery);
        SessionState.SetInt(StepKey, edgeStep);
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        if (!SessionState.GetBool(ActiveKey, false)) return;
        player = null; started = false; failed = false; waitFrames = 0; stack.Clear();
        wallStart = (float)EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    static void Finish(string error = null)
    {
        EditorApplication.update -= Tick;
        SessionState.SetBool(ActiveKey, false);
        if (player) player.moveInput = Vector2.zero;
        if (error != null) { failed = true; report?.AppendLine("HATA: " + error); Debug.LogError("[Probe] " + error); }
        if (report != null && dir != null)
        {
            report.AppendLine(failed ? "SONUÇ: BAŞARISIZ" : "SONUÇ: BAŞARILI");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "probe_report.txt"), report.ToString());
            Debug.Log("[Probe]\n" + report);
        }
        if (Application.isBatchMode) EditorApplication.Exit(failed ? 1 : 0);
        else EditorApplication.ExitPlaymode();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying)
        {
            if (EditorApplication.timeSinceStartup - wallStart > 180) Finish("Play moduna girilemedi.");
            return;
        }
        try
        {
            if (!started)
            {
                if (!player) player = Object.FindFirstObjectByType<Player>();
                if (!player) { if (++waitFrames > 900) Finish("Sahnede Player bulunamadı."); return; }
                if (++waitFrames < 60) return; // sahne otursun
                started = true;
                dir = SessionState.GetString(DirKey, "Temp/WorldProbe");
                Directory.CreateDirectory(dir);
                report = new StringBuilder();
                stack.Push(Run());
            }
            while (true)
            {
                if (stack.Count == 0) { Finish(); return; }
                IEnumerator top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator child) { stack.Push(child); continue; }
                return;
            }
        }
        catch (System.Exception e)
        {
            Finish("İstisna: " + e);
        }
    }

    // =====================================================================
    static IEnumerator Run()
    {
        bool noScenery = SessionState.GetBool(NoSceneryKey, false);
        if (noScenery)
        {
            GameObject scenery = GameObject.Find(SceneryRoot);
            if (scenery) scenery.SetActive(false);
            Physics.SyncTransforms();
        }
        report.AppendLine(noScenery ? "MOD: manzara KAPALI (karşılaştırma)" : "MOD: manzara açık");
        Vector3 start = player.transform.position;
        baseY = start.y;
        report.AppendLine($"Başlangıç {start:F2}, karakter taban yüksekliği {baseY:F2}");

        // ---- 1) serbest yürüyüş
        report.AppendLine("--- Serbest yürüyüş");
        yield return Walk(Vector2.zero, 1.2f);
        LogWalk("bekleme", null);
        Shot("play_00_baslangic");
        yield return Walk(Vector2.left, 3f);
        LogWalk("batıya yürüyüş", null);
        yield return Walk(Vector2.down, 3f);
        LogWalk("güneye yürüyüş", null);
        Shot("play_01_guney");

        // ---- 2) Kamp -> Merkez köprüsü, gidiş-dönüş
        report.AppendLine("--- Köprü (Kamp <-> Merkez)");
        if (FindBridgeX(out float bridgeX, out float zSouth, out float zNorth))
        {
            yield return Teleport(new Vector3(bridgeX, baseY + 0.05f, zSouth - 0.5f));
            yield return Walk(Vector2.up, (zNorth - zSouth + 4f) / 5f + 1f);
            float z = player.transform.position.z;
            LogWalk($"köprüden kuzeye (x={bridgeX:F2}, z {zSouth:F1}->{zNorth:F1})", z > zNorth + 0.5f ? null : $"karşıya geçemedi (z={z:F2}, engel: {Blocker(Vector3.forward)})");
            Shot("play_02_kopru_kuzey");
            yield return Teleport(new Vector3(bridgeX, baseY + 0.05f, zNorth + 0.5f));
            yield return Walk(Vector2.down, (zNorth - zSouth + 4f) / 5f + 1f);
            z = player.transform.position.z;
            LogWalk("köprüden güneye dönüş", z < zSouth - 0.5f ? null : $"geri dönemedi (z={z:F2}, engel: {Blocker(Vector3.back)})");
        }
        else
        {
            failed = true;
            report.AppendLine("FAIL köprü bulunamadı");
        }

        // ---- 3) kenar taraması
        report.AppendLine("--- Kenar taraması (kenar karosundan dışarı doğru 0,7 sn yürüyüş)");
        int step = SessionState.GetInt(StepKey, 4);
        List<WorldBeautifier.EdgeSample> edges = WorldBeautifier.CollectEdges(SceneManager.GetActiveScene());
        var perIsland = new Dictionary<string, int[]>(); // 0 kapalı-tuttu 1 kapalı-geçti 2 kapalı-düştü 3 açık-geçti 4 açık-takıldı 5 açık-düştü 6 atlandı
        var order = new List<string>();
        var details = new List<string>();
        int closedIndex = 0;
        string shotIsland = null;
        foreach (var e in edges)
        {
            if (!perIsland.TryGetValue(e.island, out int[] c)) { perIsland[e.island] = c = new int[7]; order.Add(e.island); }
            if (!e.open && (closedIndex++ % step) != 0) continue;
            var pos = new Vector3(e.cell.x + 0.5f, baseY + 0.05f, e.cell.y + 0.5f);
            if (Occupied(pos)) { c[6]++; continue; }
            yield return Teleport(pos);
            if (shotIsland != e.island && !e.open)
            {
                shotIsland = e.island;
                yield return Walk(Vector2.zero, 1.6f); // kamera yetişsin
                Shot("play_kenar_" + e.island);
            }
            Vector3 from = player.transform.position;
            var d3 = new Vector3(e.dir.x, 0f, e.dir.y);
            yield return Walk(new Vector2(e.dir.x, e.dir.y), 0.7f);
            float moved = Vector3.Dot(player.transform.position - from, d3);
            bool fell = minY < baseY - 0.25f;
            bool passed = moved > 0.8f;
            if (e.open)
            {
                if (fell) { c[5]++; details.Add($"  DÜŞTÜ (açıklık) {e.island} hücre {e.cell} yön {e.dir}: en düşük y {minY:F2}"); }
                else if (passed) c[3]++;
                else { c[4]++; details.Add($"  takıldı (açıklık) {e.island} hücre {e.cell} yön {e.dir}: {moved:F2} m, engel: {Blocker(d3)}"); }
            }
            else
            {
                if (fell) { c[2]++; details.Add($"  DÜŞTÜ {e.island} hücre {e.cell} yön {e.dir}: en düşük y {minY:F2}"); }
                else if (passed) { c[1]++; details.Add($"  geçti (kapalı kenar) {e.island} hücre {e.cell} yön {e.dir}: {moved:F2} m, zemin: {Under()}"); }
                else c[0]++;
            }
        }
        int falls = 0, leaks = 0;
        foreach (string name in order)
        {
            int[] c = perIsland[name];
            falls += c[2] + c[5]; leaks += c[1];
            report.AppendLine($"{name}: kapalı kenar -> tuttu {c[0]}, geçti {c[1]}, düştü {c[2]} | açıklık -> geçti {c[3]}, takıldı {c[4]}, düştü {c[5]} | dolu karo atlandı {c[6]}");
        }
        foreach (string line in details) report.AppendLine(line);
        report.AppendLine($"Kenar taraması toplamı: düşme {falls}, kapalı kenardan geçme {leaks}");
        if (falls > 0 || leaks > 0) failed = true;

        yield return Teleport(start);
        yield return Walk(Vector2.zero, 1.5f);
        Shot("play_99_son");
    }

    // =====================================================================
    static IEnumerator Walk(Vector2 input, float seconds)
    {
        float t0 = Time.time;
        minY = maxY = player.transform.position.y;
        lowInfo = highInfo = null;
        while (Time.time - t0 < seconds)
        {
            player.moveInput = input;
            float y = player.transform.position.y;
            if (y < minY) { minY = y; if (y < baseY - 0.12f) lowInfo = Under(); }
            if (y > maxY) { maxY = y; if (y > baseY + 0.12f) highInfo = Under(); }
            yield return null;
        }
        player.moveInput = Vector2.zero;
        yield return null;
    }

    static void LogWalk(string name, string problem)
    {
        Vector3 p = player.transform.position;
        string note = "";
        if (lowInfo != null) note += $" | alçalma {minY:F2}: {lowInfo}";
        if (highInfo != null) note += $" | yükselme {maxY:F2}: {highInfo}";
        if (problem == null && minY < baseY - 0.9f) problem = $"karakter düştü (en düşük y {minY:F2})";
        if (problem != null) failed = true;
        report.AppendLine($"{(problem == null ? "OK  " : "FAIL")} {name}: son konum {p:F2}, y {minY:F2}..{maxY:F2}{note}{(problem == null ? "" : " -> " + problem)}");
    }

    static IEnumerator Teleport(Vector3 pos)
    {
        player.moveInput = Vector2.zero;
        player.controller.enabled = false;
        player.transform.position = pos;
        player.controller.enabled = true;
        Physics.SyncTransforms();
        for (int i = 0; i < 4; i++) yield return null;
    }

    static bool Occupied(Vector3 feet)
    {
        Vector3 a = feet + Vector3.up * 0.35f, b = feet + Vector3.up * 0.95f;
        foreach (Collider col in Physics.OverlapCapsule(a, b, 0.24f, ~0, QueryTriggerInteraction.Ignore))
            if (!col.transform.IsChildOf(player.transform)) return true;
        return false;
    }

    static string Under()
    {
        Vector3 p = player.transform.position;
        foreach (RaycastHit hit in SortedHits(Physics.RaycastAll(p + Vector3.up * 0.6f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore)))
            if (!hit.collider.transform.IsChildOf(player.transform)) return PathOf(hit.collider.transform);
        return "(boşluk)";
    }

    static string Blocker(Vector3 direction)
    {
        Vector3 p = player.transform.position;
        Vector3 a = p + Vector3.up * 0.35f, b = p + Vector3.up * 0.95f;
        foreach (RaycastHit hit in SortedHits(Physics.CapsuleCastAll(a, b, 0.2f, direction, 0.8f, ~0, QueryTriggerInteraction.Ignore)))
            if (!hit.collider.transform.IsChildOf(player.transform)) return PathOf(hit.collider.transform);
        return "(yok)";
    }

    static RaycastHit[] SortedHits(RaycastHit[] hits)
    {
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        return hits;
    }

    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (int i = 0; t && i < 5; i++, t = t.parent) parts.Insert(0, t.name);
        return (t ? ".../" : "") + string.Join("/", parts);
    }

    /// <summary>Kamp ile Merkez ada arasındaki boşlukta yürüme seviyesindeki yüzeyi (köprüyü) arar.</summary>
    static bool FindBridgeX(out float x, out float zSouth, out float zNorth)
    {
        x = 0f; zSouth = 0f; zNorth = 0f;
        float campMaxZ = float.MinValue, centralMinZ = float.MaxValue, minX = float.MaxValue, maxX = float.MinValue;
        foreach (var e in WorldBeautifier.CollectEdges(SceneManager.GetActiveScene()))
        {
            if (e.island == "Camping_Area")
            {
                campMaxZ = Mathf.Max(campMaxZ, e.cell.y + 1f);
                minX = Mathf.Min(minX, e.cell.x); maxX = Mathf.Max(maxX, e.cell.x + 1f);
            }
            else if (e.island == "Central_Island") centralMinZ = Mathf.Min(centralMinZ, e.cell.y);
        }
        if (campMaxZ == float.MinValue || centralMinZ == float.MaxValue) return false;
        float zMid = (campMaxZ + centralMinZ) * 0.5f, sum = 0f;
        int n = 0;
        for (float sx = minX; sx <= maxX; sx += 0.2f)
            if (Physics.Raycast(new Vector3(sx, baseY + 2.5f, zMid), Vector3.down, out RaycastHit hit, 4f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.point.y - 1f) < 0.3f) { sum += sx; n++; }
        if (n == 0) return false;
        x = sum / n; zSouth = campMaxZ; zNorth = centralMinZ;
        return true;
    }

    static void Shot(string name)
    {
        Camera cam = Camera.main;
        if (!cam) return;
        const int w = 1600, h = 900;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }
}
