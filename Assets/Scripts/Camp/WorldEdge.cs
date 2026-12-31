using UnityEngine;

/// <summary>
/// Adaların kenarındaki görünmez duvarları oyun başında kaldırır ve çimenli dış kenarı basılabilir yapar:
/// oyuncu yalnızca gerçek uçurumdan düşer. Suya girilmez.
/// </summary>
public static class WorldEdge
{
    /// <summary>Dış kenar bu katmandadır; köylüler (WalkPaths) burayı yol saymaz, karolarda yürür.</summary>
    public const int RimLayer = 2;

    public static void Open()
    {
        GameObject world = GameObject.Find("World_Scenery");
        if (!world) return;
        Transform islands = world.transform.Find("Islands"), barriers = world.transform.Find("Barriers");
        if (islands)
            foreach (Transform island in islands)
            {
                if (!island.TryGetComponent(out MeshFilter f)) continue;
                island.gameObject.layer = RimLayer;
                if (!island.TryGetComponent(out MeshCollider c)) c = island.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = f.sharedMesh;
                foreach (Renderer r in island.GetComponentsInChildren<Renderer>()) MakeSolid(r, island);
            }
        if (barriers)
            foreach (BoxCollider w in barriers.GetComponentsInChildren<BoxCollider>()) w.enabled = false;
        // Göletin dibinden çıkılamaz: suyun üstünü kapat
        Physics.SyncTransforms();
        foreach (BoxCollider c in Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
        {
            if (c.transform.parent && c.transform.parent.name == "Surface") AddStep(c, world.transform);
            if (!c.name.StartsWith("Cube_Water")) continue;
            Bounds b = c.bounds;
            var wall = new GameObject("Water Wall") { layer = RimLayer }.AddComponent<BoxCollider>();
            wall.transform.SetParent(world.transform, true);
            wall.transform.position = new Vector3(b.center.x, b.max.y + 1.5f, b.center.z);
            wall.size = new Vector3(b.size.x, 3, b.size.z);
        }
        Physics.SyncTransforms();
    }

    /// <summary>Çukurdaki karenin yanı bir adımdan yüksekse araya görünmez yarım basamak koyar (kristal ocağı).</summary>
    static void AddStep(BoxCollider tile, Transform parent)
    {
        Bounds b = tile.bounds;
        if (b.max.y < 0.4f || b.max.y > 0.7f || Height(b.center) > b.max.y + 0.05f) return;
        foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
        {
            float side = Height(b.center + d);
            if (side < b.max.y + 0.3f || side > 1.1f) continue;
            float rise = (side - b.max.y) / 2;
            var step = new GameObject("Half Step") { layer = RimLayer }.AddComponent<BoxCollider>();
            step.transform.SetParent(parent, true);
            step.transform.position = new Vector3(b.center.x, b.max.y + rise / 2, b.center.z) + d * 0.3f;
            step.size = new Vector3(d.x != 0 ? 0.4f : 1, rise, d.z != 0 ? 0.4f : 1);
        }
    }

    static float Height(Vector3 p) =>
        Physics.Raycast(new Vector3(p.x, 1.4f, p.z), Vector3.down, out RaycastHit hit, 1.4f, ~(1 << RimLayer), QueryTriggerInteraction.Ignore) ? hit.point.y : 0;

    /// <summary>Kenardaki süs ağaç ve kayaların içinden geçilmesin.</summary>
    static void MakeSolid(Renderer r, Transform island)
    {
        bool tree = r.name.Contains("Tree");
        if (r.transform == island || !tree && !r.name.Contains("Rock") || r.GetComponentInParent<Collider>().transform != island) return;
        Bounds b = r.bounds;
        if (b.size.y < 0.5f) return;
        var solid = new GameObject("Solid") { layer = RimLayer }.AddComponent<CapsuleCollider>();
        solid.transform.SetParent(r.transform.parent, true);
        solid.transform.position = tree ? new Vector3(r.transform.position.x, b.min.y, r.transform.position.z) : b.center;
        solid.radius = tree ? 0.3f : Mathf.Min(b.extents.x, b.extents.z) * 0.85f;
        solid.height = tree ? 4 : b.size.y + 2 * solid.radius;
    }
}
