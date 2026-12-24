using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static partial class IslandBuilder
{
    const string CrystalRoot = "Crystal_Island";
    const string CrystalDir = K + "Crystals/";
    static readonly string[] CrystalVeins = {
        "CrystalGroupPink18", "CrystalGroupBlue18", "CrystalGroupPink8", "CrystalGroupBlue8"
    };

    [MenuItem("Cloud Harvest/Islands/Build Crystal Island")]
    static void BuildCrystalIsland()
    {
        if (!CanBuild()) return;
        var quarry = FindRoot(QuarryName);
        var north = quarry ? quarry.transform.Find("FutureLandings/North_Walk") : null;
        var freight = quarry ? quarry.transform.Find("WagonRoute_QuarryToTrade") : null;
        var route = freight ? freight.GetComponent<WagonRoute>() : null;
        var junction = freight ? freight.Find("Branch_16") : null;
        if (!north || !junction || !route || junction.GetSiblingIndex()+1 >= route.Count)
        {
            Debug.LogWarning("[Islands] Taş ocağının kuzey çıkışı ve ticaret yük hattı gerekli.");
            return;
        }
        ClearCaches();
        foreach (var vein in CrystalVeins)
            if (!Load(CrystalDir+vein+".prefab")) { ReportMissing(); return; }
        if (!ConfirmReplace(CrystalRoot)) return;
        BeginIsland(DefaultSeed+47,-16,16,-13,13,11.8f,9.2f,false);
        MarkRect(new RectInt(-1,-5,2,12),Use.Path);
        MarkRect(new RectInt(-6,-2,12,2),Use.Path);
        MarkRect(new RectInt(4,-2,2,5),Use.Station);
        MarkRect(new RectInt(6,-3,1,6),Use.Rail);
        GenerateShape(Vector2Int.zero);
        int south = Landing(0,-3,0,-1,Use.Path);
        int railEdge = Landing(6,-2,0,-1,Use.Rail);
        ComputeCoastDistance();
        for (int x=MinX;x<=MaxX;x++)
            for (int z=MinZ;z<=MaxZ;z++)
                if (IsLand(x,z) && GetUse(x,z)==Use.Free && (Coast(x,z)>1 || Noise(x,z,0.24f)>0.48f))
                    SetUse(x,z,Use.Plaza);
        var root = new GameObject(CrystalRoot);
        Transform t = root.transform;
        float y = Surface(0);
        t.position = north.position + new Vector3(-0.5f,-y,22.5f);
        BuildTerrain(t);
        BridgeLine(Group(t,"Bridge_ToQuarry"),false,0.5f,t.InverseTransformPoint(north.position).z+1f,south-0.5f);

        // Reserve the full footprint of each vein, including the open paths on either side.
        var veins = Group(t,"CrystalVeins");
        Group(t,"CollectibleCrystals");
        void Vein(int x,int z,float width,int variant)
        {
            int radius = Mathf.CeilToInt((width-1f)*0.5f);
            for (int i=x-radius;i<=x+radius;i++)
                for (int j=z-radius;j<=z+radius;j++)
                    if (!IsLand(i,j) || IsOccupied(i,j) || (GetUse(i,j)!=Use.Plaza && GetUse(i,j)!=Use.Free)) return;
            string path = CrystalDir+CrystalVeins[variant]+".prefab";
            Vector3 size = MeasureSize(path);
            var go = PlaceCentered(path,veins,x+0.5f,z+0.5f,y,90f*rng.Next(4),
                width/Mathf.Max(0.01f,size.x,size.z));
            if (!go) return;
            for (int i=x-radius;i<=x+radius;i++)
                for (int j=z-radius;j<=z+radius;j++) Occupy(i,j);
        }
        Vein(-5,3,4.1f,0);
        Vein(3,5,2.7f,1);
        Vein(-5,-5,2.4f,2);
        Vein(8,1,2.2f,3);
        var loading = Group(t,"Crystal_Loading");
        PlaceCentered(Containers+"rpgpp_lt_crate_01.prefab",loading,4.8f,2f,y,10f,0.7f);
        BuildCrystalFreight(t,railEdge,route,junction.GetSiblingIndex());
        DressCrystalLandscape(t);
        FillCrystalBeds(t);
        EndIsland(root,CrystalRoot);
        Selection.activeGameObject=root;
        ReportMissing();
    }

    [MenuItem("Cloud Harvest/Islands/Fill Crystal Collectibles")]
    static void FillExistingCrystalBeds()
    {
        if (!CanBuild()) return;
        var island = FindRoot(CrystalRoot);
        if (!island) return;
        ClearCaches();
        if (FillCrystalBeds(island.transform) > 0)
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(island.scene);
        ReportMissing();
    }

    static int FillCrystalBeds(Transform island)
    {
        var loose = island.Find("CollectibleCrystals");
        var ground = island.Find("Terrain/Surface");
        if (!ground || !loose) return 0;
        var occupied = new HashSet<Vector2Int>();
        var blocked = new List<Bounds>();
        foreach (string group in new[] { "CrystalVeins", "CrystalLandscape/PrismRidge",
            "CrystalLandscape/LakesideTrees", "CrystalLandscape/BankPlants", "Crystal_Loading",
            "RailBridge_ToQuarryLine/Rails", "CollectibleCrystals" })
        {
            var parent = island.Find(group);
            if (!parent) continue;
            foreach (Transform piece in parent)
            {
                var bounds = RendererBounds(piece.gameObject);
                if (!bounds.HasValue) continue;
                blocked.Add(bounds.Value);
                if (parent != loose) continue;
                var center = island.InverseTransformPoint(bounds.Value.center);
                occupied.Add(new Vector2Int(Mathf.FloorToInt(center.x), Mathf.FloorToInt(center.z)));
            }
        }

        int added = 0;
        foreach (Transform tile in ground)
        {
            var position = tile.localPosition;
            var cell = new Vector2Int(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.z));
            // These two ground prefabs are used for paths, station platforms and track beds.
            var source = PrefabUtility.GetCorrespondingObjectFromSource(tile.gameObject);
            if (!source || source.name == "Cube_Ground" || source.name == "Cube_GroundWGrass_6" ||
                CrystalLakeCell(cell.x, cell.y) || occupied.Contains(cell)) continue;
            float top = island.InverseTransformPoint(tile.GetComponent<Renderer>().bounds.max).y;
            var random = new System.Random(unchecked(DefaultSeed ^ cell.x * 73856093 ^ cell.y * 19349663));
            string model = CrystalDir + CrystalVeins[random.Next(CrystalVeins.Length)] + ".prefab";
            Vector3 size = MeasureSize(model);
            int yaw = 90 * random.Next(4);
            // Try a smaller cluster near a rock or tree if the full cluster doesn't fit.
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float width = (attempt == 0 ? 0.72f : 0.46f) + 0.16f * (float)random.NextDouble();
                float scale = width / Mathf.Max(size.x, size.z);
                float room = 0.47f - width * 0.5f;
                float x = cell.x + 0.5f + room * (2f * (float)random.NextDouble() - 1f);
                float z = cell.y + 0.5f + room * (2f * (float)random.NextDouble() - 1f);
                var center = island.TransformPoint(new Vector3(x, top + size.y * scale * 0.5f, z));
                var footprint = new Bounds(center, new Vector3(width, size.y * scale, width));
                if (blocked.Exists(footprint.Intersects)) continue;
                var gem = PlaceCentered(model, loose, x, z, top, yaw, scale);
                if (!gem) break;
                MakeCollectible(gem, CollectibleType.Diamond);
                Undo.RegisterCreatedObjectUndo(gem, "Fill Crystal Collectibles");
                occupied.Add(cell);
                added++;
                break;
            }
        }
        Debug.Log($"[Islands] Kristal Adası: {added} yeni kristal, toplam {loose.childCount}.");
        return added;
    }

    [MenuItem("Cloud Harvest/Islands/Dress Crystal Island")]
    static void UpdateCrystalLandscape()
    {
        if (!CanBuild()) return;
        var island = FindRoot(CrystalRoot);
        if (!island || island.transform.Find("CrystalLandscape")) return;
        ClearCaches();
        Undo.RegisterFullObjectHierarchyUndo(island, "Dress Crystal Island");
        DressCrystalLandscape(island.transform);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(island.scene);
        ReportMissing();
    }

    // Cell centres follow the same 1 m grid as the quarry landing and the loading platform.
    static bool CrystalLakeCell(int x, int z)
    {
        switch (z)
        {
            case 1: return x >= -9 && x <= -8;
            case 0: return x >= -10 && x <= -7;
            case -1: return x >= -10 && x <= -7;
            case -2: return x >= -9 && x <= -7;
            case -3: return x >= -9 && x <= -6;
            case -4: return x >= -8 && x <= -6;
            default: return false;
        }
    }

    static void DressCrystalLandscape(Transform island)
    {
        var ground = island.Find("Terrain/Surface");
        var scenery = Group(island, "CrystalLandscape");
        Undo.RegisterCreatedObjectUndo(scenery.gameObject, "Dress Crystal Island");
        var ridge = Group(scenery, "PrismRidge");
        var lake = Group(scenery, "Lake");
        var grove = Group(scenery, "LakesideTrees");
        var bank = Group(scenery, "BankPlants");
        float y = Surface(0);
        var blocked = new List<Bounds>();
        const string water = K + "Planes/Plane_Water.prefab";
        float waterScale = 1f / MeasureSize(water).x;
        foreach (Transform tile in ground)
        {
            int x = Mathf.FloorToInt(tile.localPosition.x), z = Mathf.FloorToInt(tile.localPosition.z);
            if (CrystalLakeCell(x, z))
            {
                tile.localPosition += Vector3.down * 0.18f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(tile);
                PlaceCentered(water, lake, x + 0.5f, z + 0.5f, y - 0.08f, 0, waterScale);
            }
            else if ((x < -6 || (z < -3 && x < -1) || x > 7) && tile.name == "Cube_Rock_2")
            {
                // Keep the existing tile and collider; use the Kubikos grassy bank mesh on its surface.
                string model = (x + z) % 4 == 0 ? "Cube_SoilWGrass_4" : "Cube_SoilWGrass_1";
                var grass = Load(CubeDir + model + ".prefab");
                var mesh = tile.GetComponent<MeshFilter>();
                var renderer = tile.GetComponent<MeshRenderer>();
                mesh.sharedMesh = grass.GetComponent<MeshFilter>().sharedMesh;
                renderer.sharedMaterials = grass.GetComponent<MeshRenderer>().sharedMaterials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        void Landmark(Transform parent, string model, float x, float z, float width, float height, float yaw)
        {
            // Stretch only the vertical axis, with the base anchored at ground level.
            var pivot = Anchor(parent, System.IO.Path.GetFileNameWithoutExtension(model), new Vector3(x, y, z));
            var size = MeasureSize(model);
            float scale = width / Mathf.Max(size.x, size.z);
            var piece = PlaceCentered(model, pivot, 0, 0, 0, yaw, scale);
            pivot.localScale = new Vector3(1, height / (size.y * scale), 1);
            var bounds = RendererBounds(piece);
            if (bounds.HasValue) blocked.Add(bounds.Value);
        }

        Landmark(ridge, CrystalDir+"Crystal1_Pink.prefab", -3.9f, 6.4f, 3.4f, 9.2f, 16);
        Landmark(ridge, CrystalDir+"Crystal3_Blue.prefab", -6.1f, 4.9f, 2.5f, 5.8f, 68);
        Landmark(ridge, CrystalDir+"Crystal2_Pink.prefab", -2.6f, 7.6f, 2.5f, 6.4f, 132);
        Landmark(ridge, CrystalDir+"Crystal4_Blue.prefab", -0.6f, 8.5f, 2.5f, 4.1f, 23);
        Landmark(ridge, CrystalDir+"CrystalGroupPink18.prefab", -4.2f, 5.2f, 4.7f, 3.4f, 70);
        Landmark(ridge, CrystalDir+"CrystalGroupBlue8.prefab", -6.6f, 3.6f, 2.6f, 2.1f, 190);
        Landmark(ridge, CrystalDir+"Crystal2_Blue.prefab", 2.8f, 7.1f, 2.1f, 4.9f, 310);
        Landmark(ridge, RockDir+"RockLayered_2 (1).prefab", -5.6f, 6.3f, 3.7f, 2.4f, 90);
        Landmark(ridge, RockDir+"RockLayered_3 (1).prefab", -1.9f, 8.1f, 3.2f, 2, 180);

        Landmark(grove, PlantDir+"Tree_2.prefab", -9.4f, 2.7f, 2.7f, 3.4f, 25);
        Landmark(grove, PlantDir+"Tree_4.prefab", -8.1f, 4.2f, 2.0f, 2.6f, 105);
        Landmark(grove, PlantDir+"Tree_4.prefab", -8.7f, -4.5f, 2.2f, 2.8f, 60);
        Landmark(grove, ForestPines[0], 9.2f, -2.4f, 2.2f, 3.6f, 40);
        Landmark(grove, ForestPines[1], 8.6f, -4.7f, 1.5f, 2.5f, 100);
        foreach (var p in new[] { new Vector2(-9.2f, 1.6f), new Vector2(-6.6f, 0.4f),
            new Vector2(-9.6f, -2.6f), new Vector2(-5.6f, -3.5f), new Vector2(-7.3f, -4.5f) })
            Landmark(bank, PlantDir+"Grass5.prefab", p.x, p.y, 0.65f, 0.5f, p.x * 25f);

        // Keep loose gems accessible even where the lake replaces their previous ground.
        foreach (Transform vein in island.Find("CrystalVeins")) blocked.Add(RendererBounds(vein.gameObject).Value);
        var loose = island.Find("CollectibleCrystals");
        var move = new List<Transform>();
        foreach (Transform gem in loose)
        {
            var b = RendererBounds(gem.gameObject).Value;
            var c = island.InverseTransformPoint(b.center);
            if (CrystalLakeCell(Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.z)) || blocked.Exists(b.Intersects))
                move.Add(gem);
            else blocked.Add(b);
        }
        foreach (Transform gem in move)
        {
            var b = RendererBounds(gem.gameObject).Value;
            foreach (Transform tile in ground)
            {
                var p = tile.localPosition;
                if (Mathf.Abs(p.x) < 1.8f || (p.x > 3 && p.x < 8) || Mathf.Abs(p.z+1) < 1.5f ||
                    CrystalLakeCell(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z))) continue;
                var spot = new Bounds(island.TransformPoint(new Vector3(p.x, y+b.extents.y, p.z)), b.size);
                spot.Expand(new Vector3(0.45f, 0, 0.45f));
                if (blocked.Exists(spot.Intersects)) continue;
                gem.position += spot.center - b.center;
                PrefabUtility.RecordPrefabInstancePropertyModifications(gem);
                blocked.Add(spot);
                break;
            }
        }
    }

    static void BuildCrystalFreight(Transform island,int railEdge,WagonRoute quarry,int join)
    {
        var deck=Group(island,"RailBridge_ToQuarryLine");
        var rails=Group(deck,"Rails");
        var bents=Group(deck,"Trestles");
        var route=Group(island,"WagonRoute_CrystalToTrade").gameObject.AddComponent<WagonRoute>();
        route.requiredConnection=deck.gameObject;
        route.routeOpen=true;
        float y=Surface(0);
        Vector3 lift=Vector3.up*(railHeight*0.5f);
        RailLine(rails,false,6.5f,railEdge,3f,y);
        Anchor(route.transform,"LoadCrystal",new Vector3(6.5f,y,2.5f)+lift);
        Vector3 start=new Vector3(6.5f,y,railEdge);
        Vector3 end=island.InverseTransformPoint(quarry.GetWaypoint(join).position)-lift;
        Vector3 direction=(quarry.GetWaypoint(join+1).position-quarry.GetWaypoint(join).position).normalized;
        float handle=Vector3.Distance(start,end)*0.38f;
        Vector3 c1=start+Vector3.back*handle, c2=end-island.InverseTransformDirection(direction)*handle;
        // Resample the bend at the prefab length so the sleepers keep their spacing.
        var curve=new List<Vector3> {start};
        var distances=new List<float> {0};
        float total=0;
        for (int k=1;k<=96;k++)
        {
            float u=k/96f,v=1f-u;
            Vector3 p=v*v*v*start+3*v*v*u*c1+3*v*u*u*c2+u*u*u*end;
            total+=Vector3.Distance(curve[k-1],p);
            curve.Add(p); distances.Add(total);
        }
        int count=Mathf.CeilToInt(total/railLen), index=1;
        Vector3 a=start;
        for (int k=0;k<count;k++)
        {
            float d=total*((k+1f)/count);
            while(index<96 && distances[index]<d) index++;
            Vector3 b=Vector3.Lerp(curve[index-1],curve[index],Mathf.InverseLerp(distances[index-1],distances[index],d));
            Vector3 offset=Vector3.up*(0.025f*Mathf.InverseLerp(5,0,total-d));
            PlaceTrestleSpan(deck,rails,bents,a+offset,b+offset,k);
            if(k%2==0) Anchor(route.transform,$"Spur_{k:D2}",a+lift);
            a=b;
        }
        for (int k=join;k<quarry.Count;k++)
            Anchor(route.transform,quarry.GetWaypoint(k).name,island.InverseTransformPoint(quarry.GetWaypoint(k).position));
    }
}
