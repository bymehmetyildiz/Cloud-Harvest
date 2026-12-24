using UnityEditor;
using UnityEngine;

public static partial class IslandBuilder
{
    const string QuarryName = "Quarry_Island";

    [MenuItem("Cloud Harvest/Islands/Build Quarry Island")]
    static void BuildQuarryIsland()
    {
        if (!CanBuild()) return;
        var forest = FindRoot(ForestRootName);
        var railway = FindRoot(TimberLine);
        var trunk = railway ? railway.GetComponentInChildren<WagonRoute>() : null;
        var ground = forest ? forest.transform.Find("Terrain/Surface") : null;
        if (!ground || !trunk || trunk.Count < 3)
        {
            Debug.LogWarning("[Islands] Önce Orman Adası ve Orman–Ticaret hattını kur.");
            return;
        }
        Transform forestLanding = null;
        foreach (Transform tile in ground)
        {
            if (Mathf.Abs(tile.localPosition.x + 7.5f) > 0.02f) continue;
            if (!forestLanding || tile.position.z > forestLanding.position.z) forestLanding = tile;
        }
        if (!forestLanding) return;
        ClearCaches();
        if (!Load(TimberBeam) || !Load(ItemDir + "Railway.prefab"))
        { ReportMissing(); return; }

        // Join the eastbound straight. All subsequent points use the existing trade route.
        Vector3 unload = trunk.GetWaypoint(trunk.Count - 1).position;
        int junction = -1;
        for (int i = 1; i < trunk.Count - 1; i++)
        {
            var p = trunk.GetWaypoint(i).position;
            if (p.x > forestLanding.position.x + 35 && Mathf.Abs(p.z - unload.z) < 0.01f)
            { junction = i; break; }
        }
        if (junction < 0) { Debug.LogWarning("[Islands] Ticaret yönünde ortak ray bulunamadı."); return; }
        if (!ConfirmReplace(QuarryName)) return;
        BeginIsland(DefaultSeed + 31, -15, 15, -13, 13, 10.8f, 8.8f, true);
        var shop = new RectInt(-5, 0, 4, 4);
        MarkRect(shop, Use.Building);
        MarkRect(new RectInt(-1,-2,3,7), Use.Path);
        MarkRect(new RectInt(-1,4,8,2), Use.Station);
        GenerateShape(Vector2Int.zero);
        int south = Landing(0,-1,0,-1,Use.Path);
        int east = Landing(1,5,1,0,Use.Rail);
        ComputeCoastDistance();
        for (int i=MinX; i<=MaxX; i++)
            for (int j=MinZ; j<=MaxZ; j++)
                if (IsLand(i,j) && GetUse(i,j)==Use.Free && (Coast(i,j)>1 || Noise(i,j,0.31f)>0.45f))
                    SetUse(i,j,Use.Plaza);

        var root = new GameObject(QuarryName);
        var t = root.transform;
        t.position = new Vector3(forestLanding.position.x-0.5f, forestLanding.position.y, Mathf.Round(unload.z)+1f);
        float y = Surface(0);
        BuildTerrain(t);
        BuildStaged(Group(t,"Stoneworks"),"Workshop",BldDir+"Workshop.FBX",null,shop,180f,3.6f,y);
        Prop(RpgDir+"Props/Misc/rpgpp_lt_wagon_01.prefab",t,4.5f,3.5f,90f,2f);
        BridgeLine(Group(t,"Bridge_ToForest"),false,0.5f,
            t.InverseTransformPoint(forestLanding.position).z+1f,south-0.5f);

        BuildQuarryBranch(t,east,trunk,junction);
        DressQuarry(t, false);
        EndIsland(root,QuarryName);
        Selection.activeGameObject=root;
        ReportMissing();
        Debug.Log("[Islands] Taş ocağı ormana ve ticaret hattına bağlandı.");
    }

    static void BuildQuarryBranch(Transform t,int east,WagonRoute trunk,int junction)
    {
        float y=Surface(0);
        var branch=Group(t,"Branch_ToTrade");
        var rails=Group(branch,"Rails");
        var bents=Group(branch,"Trestles");
        var route=Group(t,"WagonRoute_QuarryToTrade").gameObject.AddComponent<WagonRoute>();
        route.routeOpen=true;
        route.requiredConnection=branch.gameObject;
        Vector3 lift=Vector3.up*(railHeight*0.5f);
        RailLine(rails,true,5.5f,0,east+1,y);
        Anchor(route.transform,"LoadStone",new Vector3(0.5f,y,5.5f)+lift);
        Vector3 a=new Vector3(east+1,y,5.5f);
        Vector3 b=t.InverseTransformPoint(trunk.GetWaypoint(junction).position)-lift;
        // Ease out of the loading siding and approach the main rails at a shallow turnout angle.
        int n=Mathf.CeilToInt(Vector3.Distance(a,b)/railLen);
        Vector3 Point(float u)
        {
            Vector3 p=Vector3.Lerp(a,b,u);
            p.z=Mathf.Lerp(a.z,b.z,u*u*(2f-u));
            return p;
        }
        for(int i=0;i<n;i++)
        {
            Vector3 p=Point((float)i/n), q=Point((i+1f)/n);
            // A small height offset keeps the crossing sleepers from flickering at the turnout.
            float offset=Mathf.SmoothStep(0,0.018f,Mathf.InverseLerp(2.0f,0f,Mathf.Abs(p.z-b.z)));
            PlaceTrestleSpan(branch,rails,bents,p+Vector3.up*offset,q+Vector3.up*offset,i);
            if(i%2==0) Anchor(route.transform,$"Branch_{i:D2}",p+lift);
        }
        for(int i=junction;i<trunk.Count;i++)
            Anchor(route.transform,trunk.GetWaypoint(i).name,t.InverseTransformPoint(trunk.GetWaypoint(i).position));
    }
}
