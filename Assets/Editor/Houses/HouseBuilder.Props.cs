using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Binaların içine giren ya da kapı önünü kapatan sahne eşyalarını (fıçı, çuval, çiçek, ağaç...) en yakın boş yere taşır.
/// Karşılaştırma mesh'lerin zemindeki izi üzerinden, 10 cm'lik hücrelerle yapılır.
/// </summary>
public static partial class HouseBuilder
{
    internal const float Cell = 0.1f;
    const float BandLow = 1.03f, BandHigh = 2.3f; // yalnızca bu yükseklik aralığı: saçaklar ve ağaç tepeleri sayılmaz
    const float SearchRadius = 5f;

    class Prop
    {
        public GameObject go;
        public HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
    }

    [MenuItem("Cloud Harvest/Houses/Tidy Props Around Buildings")]
    static void MenuTidy()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorUtility.DisplayDialog("Eşyalar", TidyProps() + " eşya binaların içinden ve kapı önlerinden çekildi.", "Tamam");
    }

    /// <summary>Tekrar çalıştırmak güvenlidir: çakışma yoksa hiçbir şeye dokunmaz.</summary>
    public static int TidyProps()
    {
        GeneratedBuilding[] buildings = Object.FindObjectsByType<GeneratedBuilding>(FindObjectsSortMode.InstanceID);
        if (buildings.Length == 0) return 0;

        // Bina duvarları ve kapı önleri
        var solid = new HashSet<Vector2Int>();
        var doorway = new HashSet<Vector2Int>();
        var areas = new List<Bounds>();
        foreach (GeneratedBuilding gb in buildings)
        {
            foreach (MeshRenderer r in gb.GetComponentsInChildren<MeshRenderer>()) Trace(r, solid);
            TryBounds(gb.gameObject, out Bounds b);
            areas.Add(b);
            if (gb.entrance) TraceDoorway(gb.entrance, b, doorway);
        }
        var near = new HashSet<Vector2Int>(); // duvardan bir hücre boşluk
        foreach (Vector2Int c in solid)
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) near.Add(new Vector2Int(c.x + x, c.y + z));

        // Çevredeki zemin küpleri, eşyalar ve engeller
        var grass = new HashSet<Vector2Int>();
        var used = new Dictionary<Vector2Int, int>();
        var props = new Dictionary<GameObject, Prop>();
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID))
        {
            Bounds b = r.bounds;
            if (b.size.x > 6 || b.size.z > 6 || !areas.Exists(a => Mathf.Abs(a.center.x - b.center.x) < a.extents.x + SearchRadius + 2 &&
                                                                 Mathf.Abs(a.center.z - b.center.z) < a.extents.z + SearchRadius + 2)) continue;
            if (r.GetComponentInParent<GeneratedBuilding>()) continue;
            if (b.max.y < 1.06f)
            {
                // Yalnızca çimen küpü boş yer sayılır; taş yol, tarla ve patika boş kalsın
                bool tile = b.max.y > 0.95f && b.size.y > 0.15f && b.size.x > 0.9f && b.size.x < 1.2f && b.size.z > 0.9f && b.size.z < 1.2f;
                if (tile && r.sharedMaterial && r.sharedMaterial.name == "CubeAtlas3_Mat")
                    grass.Add(new Vector2Int(Mathf.FloorToInt(b.center.x), Mathf.FloorToInt(b.center.z)));
                if (b.max.y < BandLow || tile) continue;
            }
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
            if (!root) root = r.gameObject;
            if (!props.TryGetValue(root, out Prop p)) props[root] = p = new Prop { go = root };
            Trace(r, p.cells);
        }
        foreach (Prop p in props.Values) Count(used, p.cells, Vector2Int.zero, 1);

        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Tidy props around buildings");
        int moved = 0;
        foreach (Prop p in props.Values)
        {
            if (p.cells.Count == 0 || !Movable(p.go)) continue;
            int inWall = 0, inDoor = 0;
            foreach (Vector2Int c in p.cells) { if (solid.Contains(c)) inWall++; if (doorway.Contains(c)) inDoor++; }
            if (inWall < Mathf.Max(2, p.cells.Count * 0.05f) && inDoor < 2) continue;

            Count(used, p.cells, Vector2Int.zero, -1);
            bool found = FindSpot(p, near, doorway, used, grass, out Vector2Int shift);
            if (found)
            {
                Vector3 from = p.go.transform.position;
                Undo.RecordObject(p.go.transform, "Move prop");
                p.go.transform.position = from + new Vector3(shift.x * Cell, 0, shift.y * Cell);
                PrefabUtility.RecordPrefabInstancePropertyModifications(p.go.transform);
                Remember(buildings, areas, p.go.transform, from);
                moved++;
                Debug.Log($"[HouseBuilder] {p.go.name} taşındı: {from} -> {p.go.transform.position}", p.go);
            }
            else Debug.LogWarning($"[HouseBuilder] {p.go.name} için yakında boş yer yok, yerinde bırakıldı: {p.go.transform.position}", p.go);
            Count(used, p.cells, found ? shift : Vector2Int.zero, 1);
        }
        Undo.CollapseUndoOperations(undo);
        if (moved > 0) EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        return moved;
    }

    /// <summary>Ray, çit, tezgâh ve manzara parçaları bir düzenin parçasıdır; tek başına taşınmaz.</summary>
    static bool Movable(GameObject go)
    {
        for (Transform t = go.transform; t; t = t.parent)
            foreach (string s in new[] { "Rail", "Fence", "Stall", "World_Scenery", "Bridge" })
                if (t.name.Contains(s)) return false;
        return true;
    }

    static bool FindSpot(Prop p, HashSet<Vector2Int> near, HashSet<Vector2Int> doorway, Dictionary<Vector2Int, int> used, HashSet<Vector2Int> grass, out Vector2Int best)
    {
        best = Vector2Int.zero;
        int n = Mathf.RoundToInt(SearchRadius / Cell), bestCost = int.MaxValue;
        for (int x = -n; x <= n; x += 2)
            for (int z = -n; z <= n; z += 2)
            {
                int cost = x * x + z * z;
                if (cost >= bestCost || cost > n * n) continue;
                bool free = true;
                foreach (Vector2Int c0 in p.cells)
                {
                    var c = new Vector2Int(c0.x + x, c0.y + z);
                    if (near.Contains(c) || doorway.Contains(c) || (used.TryGetValue(c, out int k) && k > 0) ||
                        !grass.Contains(new Vector2Int(Mathf.FloorToInt((c.x + 0.5f) * Cell), Mathf.FloorToInt((c.y + 0.5f) * Cell)))) { free = false; break; }
                }
                if (free) { bestCost = cost; best = new Vector2Int(x, z); }
            }
        return bestCost < int.MaxValue;
    }

    /// <summary>Restore Original Buildings eşyayı eski yerine koyabilsin diye en yakın binaya yazılır.</summary>
    static void Remember(GeneratedBuilding[] buildings, List<Bounds> areas, Transform prop, Vector3 from)
    {
        foreach (GeneratedBuilding b in buildings) if (b.movedProps.Exists(m => m.prop == prop)) return;
        int best = 0;
        for (int i = 1; i < areas.Count; i++) if (areas[i].SqrDistance(from) < areas[best].SqrDistance(from)) best = i;
        Undo.RecordObject(buildings[best], "Remember prop");
        buildings[best].movedProps.Add(new GeneratedBuilding.MovedProp { prop = prop, from = from });
        PrefabUtility.RecordPrefabInstancePropertyModifications(buildings[best]);
    }

    static void PutPropsBack(GeneratedBuilding gb)
    {
        foreach (GeneratedBuilding.MovedProp m in gb.movedProps)
        {
            if (!m.prop) continue;
            Undo.RecordObject(m.prop, "Put prop back");
            m.prop.position = m.from;
            PrefabUtility.RecordPrefabInstancePropertyModifications(m.prop);
        }
    }

    static void Count(Dictionary<Vector2Int, int> used, HashSet<Vector2Int> cells, Vector2Int shift, int add)
    {
        foreach (Vector2Int c in cells) { used.TryGetValue(c + shift, out int k); used[c + shift] = k + add; }
    }

    /// <summary>Kapıdan dışarı, binanın önünden 1 m öteye kadar uzanan şerit.</summary>
    internal static void TraceDoorway(Transform door, Bounds building, HashSet<Vector2Int> cells)
    {
        Vector3 f = door.forward, side = door.right;
        float edge = Mathf.Abs(f.x) > Mathf.Abs(f.z)
            ? (f.x > 0 ? building.max.x - door.position.x : door.position.x - building.min.x)
            : (f.z > 0 ? building.max.z - door.position.z : door.position.z - building.min.z);
        for (float d = 0; d <= edge + 1f; d += Cell * 0.5f)
            for (float s = -0.6f; s <= 0.6f; s += Cell * 0.5f) cells.Add(ToCell(door.position + f * d + side * s));
    }

    internal static Vector2Int ToCell(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));

    /// <summary>Mesh'in yürüme yüksekliğindeki kısmının zemindeki izi.</summary>
    internal static void Trace(MeshRenderer r, HashSet<Vector2Int> cells)
    {
        var mf = r.GetComponent<MeshFilter>();
        if (!r.enabled || !mf || !mf.sharedMesh) return;
        Vector3[] v = mf.sharedMesh.vertices;
        int[] t = mf.sharedMesh.triangles;
        Matrix4x4 m = r.transform.localToWorldMatrix;
        for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < BandLow || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > BandHigh) continue;
            float longest = Mathf.Sqrt(Mathf.Max((a - b).sqrMagnitude, Mathf.Max((b - c).sqrMagnitude, (c - a).sqrMagnitude)));
            int n = Mathf.Clamp(Mathf.CeilToInt(longest / (Cell * 0.7f)), 1, 80);
            for (int x = 0; x <= n; x++)
                for (int y = 0; y <= n - x; y++)
                {
                    Vector3 p = a + (b - a) * (x / (float)n) + (c - a) * (y / (float)n);
                    if (p.y >= BandLow && p.y <= BandHigh) cells.Add(ToCell(p));
                }
        }
    }
}
