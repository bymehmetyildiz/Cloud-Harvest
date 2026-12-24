using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;

public static partial class IslandBuilder
{
    [MenuItem("Cloud Harvest/Islands/Remove Metal Mine")]
    public static void RemoveMetalMine()
    {
        if(!CanBuild())return;
        var root=FindRoot("Metal_Gold_Island");if(!root)return;
        var central=FindRoot("Central_Island");
        var archive=central.transform.Find("North_Mine_Approach_Backup");
        Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Remove unwanted mine island");
        if(archive)
        {
            var map=JsonUtility.FromJson<RestoreMap>(System.IO.File.ReadAllText(@"C:\Users\User\Documents\Codex\2026-09-16\cl\CentralRestoreMap.json"));
            var children=new List<Transform>();foreach(Transform t in archive)children.Add(t);
            foreach(var t in children)
            {
                Transform parent=central.transform.Find("Vegetation");
                foreach(var row in map.items)
                    if(row.name==t.name && Vector3.Distance(t.position,new Vector3(row.x,row.y,row.z))<.03f)
                    {var found=GameObject.Find(row.parent);if(found)parent=found.transform;break;}
                Undo.SetTransformParent(t,parent?parent:central.transform,"Restore north approach");
            }
            Undo.DestroyObjectImmediate(archive.gameObject);
        }
        Undo.DestroyObjectImmediate(root);Undo.CollapseUndoOperations(undo);
        EditorSceneManager.MarkSceneDirty(central.scene);
        SceneView.lastActiveSceneView.LookAt(central.transform.position+new Vector3(4,0,8),Quaternion.Euler(55,0,0),32,true);
        Debug.Log("[MetalMine] Removed island and bridge; original north approach restored.");
    }
    [MenuItem("Cloud Harvest/Islands/Finish Metal Mine")]
    public static void FinishMetalMine()
    {
        var root=FindRoot("Metal_Gold_Island");if(!root||root.transform.Find("Mine_Finishing"))return;
        ClearCaches();
        var surface=root.transform.Find("Terrain/Surface");var tiles=new List<Transform>();
        foreach(Transform tile in surface)
        {var p=tile.localPosition;if((p.x>=-1&&p.x<=2)||(p.z>=-2&&p.z<=1))tiles.Add(tile);}
        foreach(var tile in tiles)
        {var go=Spawn(CubeDir+"Cube_Ground.prefab",surface,tile.localPosition);Undo.RegisterCreatedObjectUndo(go,"Mine paths");Undo.DestroyObjectImmediate(tile.gameObject);}
        var props=Group(root.transform,"Mine_Finishing");
        foreach(var p in new[]{new Vector2(-10,-5),new Vector2(-10,5),new Vector2(-5,9),new Vector2(10,-5),new Vector2(10,4),new Vector2(8,8)})
        {
            string path=RockDir+"RockLayered_2 (1).prefab";
            PlaceCentered(path,props,p.x,p.y,1,25,FitScale(path,2.7f));
        }
        Undo.RegisterCreatedObjectUndo(props.gameObject,"Mine rock formations");
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeObject=null;SceneView.lastActiveSceneView.LookAt(root.transform.position,Quaternion.Euler(55,0,0),18,true);
        Debug.Log("[MetalMine] Contrasting paths and six rock formations added.");
    }
    const string MineResources="Assets/Models/KayKit/Recources/Assets/fbx(unity)/";
    [MenuItem("Cloud Harvest/Islands/Build Metal and Gold Island")]
    public static void BuildMetalGoldIsland()
    {
        if(!CanBuild()||FindRoot("Metal_Gold_Island"))return;
        var central=FindRoot("Central_Island");
        var ground=central?central.transform.Find("Ground"):null;if(!ground)return;
        Transform shore=null;
        foreach(Transform tile in ground)
            if(Mathf.Abs(tile.localPosition.x-8.5f)<.05f && (!shore||tile.position.z>shore.position.z))shore=tile;
        if(!shore)return;
        ClearCaches();
        foreach(string p in new[]{"Iron_Nuggets.fbx","Gold_Nuggets.fbx","Iron_Nugget_Large.fbx","Gold_Nugget_Large.fbx"})
            if(!Load(MineResources+p)){ReportMissing();return;}
        BeginIsland(DefaultSeed+91,-17,17,-15,15,13.5f,11.5f,true);
        MarkRect(new RectInt(-1,-13,3,26),Use.Path);
        MarkRect(new RectInt(-10,-2,21,3),Use.Path);
        MarkRect(new RectInt(-3,-4,7,7),Use.Plaza);
        var hut=new RectInt(3,7,4,4);MarkRect(hut,Use.Building);
        GenerateShape(Vector2Int.zero);
        int south=Landing(0,-3,0,-1,Use.Path);
        Landing(0,4,0,1,Use.Path);ComputeCoastDistance();
        for(int i=MinX;i<=MaxX;i++)for(int j=MinZ;j<=MaxZ;j++)
            if(IsLand(i,j)) { top[i-MinX,j-MinZ]=0;if(GetUse(i,j)==Use.Free)SetUse(i,j,Use.Plaza); }
        var root=new GameObject("Metal_Gold_Island");
        root.transform.position=new Vector3(shore.position.x-.5f,0,88);
        var t=root.transform;
        BuildTerrain(t);
        var bridge=Group(t,"Bridge_ToCentralIsland");
        BridgeLine(bridge,false,.5f,t.InverseTransformPoint(shore.position).z+1,south-.5f);
        var ore=Group(t,"Collectible_Ore");var cliffs=Group(t,"Rock_Formations");
        var props=Group(t,"Mine_Camp");
        BuildStaged(props,"Prospector_Hut",BldDir+"Workshop.FBX",null,hut,180,3.5f,1);
        var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/Mine_KayKit_Resources.mat");
        if(!mat)
        {
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(MineResources+"resource_bits_texture.png"));
            mat.SetFloat("_Smoothness",.25f);
            AssetDatabase.CreateAsset(mat,"Assets/Settings/Mine_KayKit_Resources.mat");
        }
        int metals=0,golds=0;
        for(int i=-12;i<=12;i+=2)for(int j=-10;j<=10;j+=2)
        {
            if(!IsLand(i,j)||Coast(i,j)<1|| Mathf.Abs(i)<3 || Mathf.Abs(j)<3 || hut.Contains(new Vector2Int(i,j)))continue;
            bool gold=i>0;
            string asset=gold?"Gold_Nuggets.fbx":"Iron_Nuggets.fbx";
            var node=PlaceCentered(MineResources+asset,ore,i+.5f,j+.5f,1,rng.Next(360),FitScale(MineResources+asset,1.3f));
            if(!node)continue;
            foreach(var r in node.GetComponentsInChildren<Renderer>())
            {var ms=r.sharedMaterials;for(int m=0;m<ms.Length;m++)ms[m]=mat;r.sharedMaterials=ms;}
            MakeCollectible(node,gold?CollectibleType.Gold:CollectibleType.Metal);
            var bounds=RendererBounds(node).Value;
            var collider=node.AddComponent<BoxCollider>();
            collider.center=node.transform.InverseTransformPoint(bounds.center);
            // Local mesh bounds give an orientation-independent collider.
            var mf=node.GetComponentInChildren<MeshFilter>();
            if(mf&&mf.transform==node.transform){collider.center=mf.sharedMesh.bounds.center;collider.size=mf.sharedMesh.bounds.size;}
            if(gold)golds++;else metals++;
        }
        for(int i=MinX;i<=MaxX;i+=3)for(int j=MinZ;j<=MaxZ;j+=3)
        {
            if(!IsLand(i,j)||Coast(i,j)>1||Mathf.Abs(i)<3||Mathf.Abs(j)<3)continue;
            string rock=RockDir+"RockLayered_2 (1).prefab";
            PlaceCentered(rock,cliffs,i+.5f,j+.5f,1,rng.Next(360),FitScale(rock,2.3f));
        }
        foreach(var p in new[]{new Vector2(-7,8),new Vector2(9,5)})
        {
            string asset=p.x<0?"Iron_Nugget_Large.fbx":"Gold_Nugget_Large.fbx";
            var large=PlaceCentered(MineResources+asset,cliffs,p.x,p.y,1,20,FitScale(MineResources+asset,2.8f));
            foreach(var r in large.GetComponentsInChildren<Renderer>())r.sharedMaterial=mat;
            MakeCollectible(large,p.x<0?CollectibleType.Metal:CollectibleType.Gold);
            large.AddComponent<BoxCollider>();if(p.x<0)metals++;else golds++;
        }
        PlaceCentered(ItemDir+"BarrelsGroup1.prefab",props,7,7,1,0,.7f);
        PlaceCentered(ItemDir+"Box.prefab",props,3,6.5f,1,0,.8f);
        PlaceCentered(ItemDir+"Flag.prefab",props,2,south+1,1,0,.7f);
        Anchor(Group(t,"Anchors"),"North_FutureConnection",new Vector3(.5f,1,12.5f));
        // Only clear the narrow north approach, leaving the restored village design intact.
        var approach=new Bounds(new Vector3(shore.position.x,2,54.5f),new Vector3(3,4,9));
        var archive=Group(central.transform,"North_Mine_Approach_Backup");
        var remove=new HashSet<GameObject>();
        foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if(!r.bounds.Intersects(approach))continue;
            var p=PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);if(!p)continue;
            string n=p.name.ToLowerInvariant();
            if(n.Contains("tree")||n.Contains("firewood")||n.Contains("mushroom")||n.Contains("rocksmall"))remove.Add(p);
        }
        foreach(var p in remove)Undo.SetTransformParent(p.transform,archive,"Clear mine approach");
        archive.gameObject.SetActive(false);Undo.RegisterCreatedObjectUndo(archive.gameObject,"Mine approach");
        EndIsland(root,"Metal and Gold Mine");AssetDatabase.SaveAssets();
        Selection.activeObject=null;
        SceneView.lastActiveSceneView.LookAt(t.position,Quaternion.Euler(55,0,0),27,true);
        ReportMissing();Debug.Log($"[MetalMine] Metal={metals}, gold={golds}, level paths, north bridge; origin={t.position}.");
        FinishMetalMine();
    }
}
