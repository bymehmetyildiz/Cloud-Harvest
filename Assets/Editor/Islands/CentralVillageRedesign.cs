using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class IslandBuilder
{
    static HashSet<Vector2Int> hubCells;
    static bool HubLand(float x,float z) => hubCells.Contains(new Vector2Int(Mathf.FloorToInt(x),Mathf.FloorToInt(z)));
    static bool HubLake(float x, float z) =>
        Mathf.Pow((x+7)/4.2f,2)+Mathf.Pow((z+3)/3.2f,2)<1 ||
        Mathf.Pow((x-14)/4.3f,2)+Mathf.Pow((z-14)/3.6f,2)<1;
    static bool HubRoad(float x, float z) =>
        (x>=1 && x<=4 && z<12) || // Arrival to square
        (z>=6 && z<=9 && x<9) || // Forest to square
        (z>=1 && z<=4 && x>=3) || // Farm exit
        (x>=6 && x<=9 && z>=7) || // Main building side promenade
        (z>=20 && z<=23 && x>=2) || // Trade exit
        (z>=11 && z<=13 && x<7) || // Bakery access
        (x>=-2 && x<=9 && z>=3 && z<=10); // Central square
    static bool HubLot(float x,float z) =>
        (x>=-2 && x<=5 && z>=12 && z<=19) ||
        (x>=-12 && x<=-6 && z>=14 && z<=20) ||
        (x>=-4 && x<=3 && z>=23 && z<=28) ||
        (x>=12 && x<=18 && z>=23 && z<=27);

    [MenuItem("Cloud Harvest/Islands/Redesign Central Village")]
    public static void RedesignCentralVillage()
    {
        if (!CanBuild()) return;
        var root = FindRoot("Central_Island");
        if (!root || root.transform.Find("Village_Design")) { Debug.LogWarning("Village design already exists, or central island is missing."); return; }
        var ground = root.transform.Find("Ground");
        if (!ground) return;
        ClearCaches(); MeasureCube(); rng = new System.Random(4187);
        const string iron = "Assets/Models/KayKit/Resources/Assets/obj/Iron_Nuggets.obj";
        string[] required = { CubeDir+"Cube_SoilWGrass_1.prefab",CubeDir+"Cube_Rock_2.prefab",CubeDir+"Cube_Ground.prefab",CubeDir+"Cube_Soil.prefab",K+"Planes/Plane_Water.prefab",BldDir+"TownHall.FBX", BldDir+"construction/TownHall_0.FBX",iron };
        foreach(var p in required) if(!Load(p)) { ReportMissing();return; }
        var cells = new List<Vector3>();
        foreach(Transform t in ground) if(t.name.StartsWith("Cube_") && t.gameObject.activeSelf) cells.Add(t.localPosition);
        hubCells=new HashSet<Vector2Int>();foreach(var p in cells)hubCells.Add(new Vector2Int(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.z)));
        Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Redesign central village");
        var archive = Group(root.transform,"Previous_Layout_Backup");
        var prior = new List<Transform>();
        foreach(Transform t in root.transform)
            if(t!=archive && t.name!="Foundation") prior.Add(t);
        foreach(var t in prior) Undo.SetTransformParent(t,archive,"Archive previous layout");
        foreach(string name in new[]{"MainHouse","Well","Baker_house","House","Market","LumberMill","Blacksmith"})
        { var go=FindRoot(name);if(go) Undo.SetTransformParent(go.transform,archive,"Archive previous buildings"); }
        archive.gameObject.SetActive(false);
        Undo.RegisterCreatedObjectUndo(archive.gameObject,"Archive layout");
        var design=Group(root.transform,"Village_Design");
        var terrain=Group(root.transform,"Ground");
        var lakes=Group(design,"Fishing_Lakes");
        var waterScale=1f/MeasureSize(K+"Planes/Plane_Water.prefab").x;
        foreach(var p in cells)
        {
            bool wet=HubLake(p.x,p.z);
            string model=wet?"Cube_Soil":HubRoad(p.x,p.z)?"Cube_Rock_2":HubLot(p.x,p.z)?"Cube_Ground":"Cube_SoilWGrass_1";
            Spawn(CubeDir+model+".prefab",terrain,p+(wet?Vector3.down*.35f:Vector3.zero));
            if(wet) PlaceCentered(K+"Planes/Plane_Water.prefab",lakes,p.x,p.z,.8f,0,waterScale);
        }
        var construction=Group(design,"01_MainHall_Construction");
        var main=Group(design,"02_MainHall_Completed");
        var homes=Group(design,"03_Settlement_Completed");
        var residents=Group(design,"04_Residents_AfterSettlement");
        HubProp(BldDir+"construction/TownHall_0.FBX",construction,1.5f,15.5f,6.5f,180);
        HubProp(BldDir+"TownHall.FBX",main,1.5f,15.5f,6.5f,180);
        HubProp("Assets/Models/LowpolyBakersHouse/Prefabs/Baker_house.prefab",homes,-9,17,5,180);
        HubProp(BldDir+"Blacksmith.FBX",homes,-.5f,25,5,180);
        HubProp(BldDir+"House.FBX",homes,11.5f,24.5f,4,180);
        var plots=Group(design,"Settlement_Plots");
        foreach(var p in new[]{new Vector2(-9,17),new Vector2(-.5f,25),new Vector2(11.5f,24.5f)})
        {
            HubProp(ItemDir+"Box.prefab",plots,p.x-1.5f,p.y, .7f,0);
            HubProp(MedDir+"Firewood_02.prefab",plots,p.x+1,p.y,.8f,90);
            HubAnchor(plots,"Build_Plot",p.x,p.y);
        }
        string[] roles={"Baker","Village_Elder","Farmer","Blacksmith"};
        Vector2[] npcPos={new Vector2(-8,12),new Vector2(3,9),new Vector2(10,3),new Vector2(1,22)};
        for(int i=0;i<roles.Length;i++)
        { var npc=HubProp(TTPrefabDir+"TT_Peasant.prefab",residents,npcPos[i].x,npcPos[i].y,.65f,180); if(npc)npc.name=roles[i]+"_Visual_Placeholder"; }
        var resources=Group(design,"Resources");
        var trees=Group(design,"Trees_Outside_Approaches");
        var flowers=Group(design,"Shore_Planting");
        // Low vegetation and small groves leave entrances and plaza sightlines open.
        Vector2[] treePos={new Vector2(-12,-5),new Vector2(-13,-1),new Vector2(-11,3),new Vector2(-7,2),new Vector2(-13,19),new Vector2(-10,22),new Vector2(-7,23),new Vector2(18,8),new Vector2(20,10),new Vector2(19,17),new Vector2(16,19),new Vector2(11,-7),new Vector2(15,-6)};
        foreach(var p in treePos) HubProp(PlantDir+"Tree_2.prefab",trees,p.x,p.y,2.6f,rng.Next(360));
        for(int i=0;i<18;i++)
        {
            float x=-13+(i%3)*2, z= -8+(i/3)*2;
            if(HubLand(x,z)&&!HubLake(x,z)) SpawnWood(resources,new Vector3(x,1,z));
        }
        for(int i=0;i<12;i++) SpawnStone(resources,new Vector3(11+(i%4)*2,1,-8+(i/4)*2),0);
        var metalMat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        metalMat.name="Village_KayKit_Resources";
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/KayKit/Resources/Assets/obj/resource_bits_texture.png");
        if(tex)metalMat.SetTexture("_BaseMap",tex);else metalMat.SetColor("_BaseColor",new Color(.4f,.48f,.56f));
        const string matPath="Assets/Settings/Village_KayKit_Resources.mat";
        var savedMat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if(!savedMat){AssetDatabase.CreateAsset(metalMat,matPath);savedMat=metalMat;}else Object.DestroyImmediate(metalMat);
        for(int i=0;i<7;i++)
        {
            var ore=HubProp(iron,resources,18+(i%2)*2,-5+(i/2)*2,1.1f,i*47);
            if(!ore)continue;
            foreach(var r in ore.GetComponentsInChildren<Renderer>()) { var mats=r.sharedMaterials;for(int m=0;m<mats.Length;m++)mats[m]=savedMat;r.sharedMaterials=mats; }
            var collectible=ore.AddComponent<Collectible>();collectible.collectibleType=CollectibleType.Metal;
        }
        for(int i=0;i<16;i++)
        {
            float x=-12+(i%4)*1.4f,z=21+(i/4)*1.2f;
            if(HubLand(x,z))SpawnMushroom(resources,new Vector3(x,1,z));
        }
        foreach(var p in cells)
            if(!HubLake(p.x,p.z)&&!HubRoad(p.x,p.z)&&!HubLot(p.x,p.z)&&rng.NextDouble()<.035)
                HubProp(PlantDir+"Flower1.prefab",flowers,p.x,p.z,.35f,0);
        var fishing=Group(design,"Fishing_Access");
        HubAnchor(fishing,"Fishing_West",-7,-6.5f);
        HubAnchor(fishing,"Fishing_East",14,10);
        HubProp(ItemDir+"Bucket.prefab",fishing,-8,-6.5f,.45f,0);
        HubProp(ItemDir+"Barrel.prefab",fishing,15,10,.6f,0);
        // Bridge landmarks are low, so they don't hide the islands behind them.
        var entrances=Group(design,"Visible_Entrances");
        foreach(var p in new[]{new Vector2(-15.5f,7.5f),new Vector2(25.5f,2.5f),new Vector2(19.5f,21.5f),new Vector2(2.5f,-10.5f)})
        { HubProp(ItemDir+"Flag.prefab",entrances,p.x,p.y+1.5f,.7f,0);HubAnchor(entrances,"Island_Connection",p.x,p.y); }
        var preview=design.gameObject.AddComponent<VillageLayoutPreview>();
        preview.construction=construction.gameObject;preview.completedTownHall=main.gameObject;
        preview.futureBuildings=homes.gameObject;preview.futureResidents=residents.gameObject;preview.Initial();
        Undo.RegisterCreatedObjectUndo(design.gameObject,"Create village layout");
        Undo.RegisterCreatedObjectUndo(terrain.gameObject,"Create village ground");
        Undo.CollapseUndoOperations(undo);
        EditorSceneManager.MarkSceneDirty(root.scene);AssetDatabase.SaveAssets();
        Selection.activeGameObject=root;
        if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.FrameSelected();
        ReportMissing();
        // Validate full renderer footprints against water, including jittered resource positions.
        PolishCentralVillage();
        Debug.Log($"[VillageDesign] Created central hub: {cells.Count} ground tiles, two lakes, three settlement plots, staged hall and four future residents.");
    }
    static GameObject HubProp(string path,Transform parent,float x,float z,float footprint,float yaw)
    {
        if(!HubLand(x,z))return null;
        if(!Load(path))return null;
        return PlaceCentered(path,parent,x,z,1,yaw,FitScale(path,footprint));
    }
    static void HubAnchor(Transform parent,string name,float x,float z)
    { var a=Group(parent,name);a.localPosition=new Vector3(x,1,z); }
}
