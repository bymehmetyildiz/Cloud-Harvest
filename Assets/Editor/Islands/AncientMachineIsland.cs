using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class IslandBuilder
{
    const string AncientRoot = "Ancient_Machine_Island";
    const string AncientCrystal = CrystalDir + "Crystal1_Blue.prefab";

    [MenuItem("Cloud Harvest/Islands/Build Ancient Machine Island")]
    public static void BuildAncientMachineIsland()
    {
        if (!CanBuild() || FindRoot(AncientRoot)) return;
        var central = FindRoot("Central_Island");
        if (!central || central.scene.path != "Assets/Scenes/SampleScene.unity") return;
        ClearCaches();
        foreach (var asset in new[] { CubeDir + "Cube_Rock_2.prefab", CubeDir + "Cube_Rock.prefab",
                    CubeDir + "Cube_SoilWGrass_1.prefab", AncientCrystal })
            if (!Load(asset)) { ReportMissing(); return; }
        var bronze = AncientMaterial("Ancient_Bronze", new Color(.39f,.22f,.085f), .65f);
        var dark = AncientMaterial("Ancient_Iron", new Color(.11f,.17f,.19f), .7f);
        var cyan = AncientMaterial("Ancient_Energy", new Color(.08f,.74f,.91f), .15f, true);
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build Ancient Machine Island");
        GameObject root = null;
        try
        {
            BeginIsland(DefaultSeed + 159, -17,17,-15,15,13.5f,11.5f,true);
            // Flat plaza and four open approaches, with no connection to any other island.
            for (int x=-8;x<=8;x++) for (int z=-8;z<=8;z++)
            {
                float r = new Vector2(x+.5f,z+.5f).magnitude;
                if (r < 6.6f) SetUse(x,z,Use.Plaza);
                else if ((x>=-1 && x<=1) || (z>=-1 && z<=1)) SetUse(x,z,Use.Path);
            }
            GenerateShape(Vector2Int.zero);
            ComputeCoastDistance();
            root = new GameObject(AncientRoot);
            var island = root.transform;
            island.position = central.transform.position + new Vector3(42f,0,70f);
            BuildTerrain(island, (x,z,u) => u == Use.Plaza || u == Use.Path
                ? (Hash(x,z,37)%11==0 ? "Cube_RockWGrass_1" : "Cube_Rock_2") : GrassCube(x,z));
            var ruins = Group(island,"Ruined_Stone_Walls");
            // The gaps between these broken wall fragments preserve a broad circuit.
            AncientWall(ruins,-9,6,7,true,new[]{2,3,4,4,2,1,1});
            AncientWall(ruins,3,7,7,true,new[]{1,2,3,3,4,3,2});
            AncientWall(ruins,-10,-6,5,false,new[]{1,2,3,4,3});
            AncientWall(ruins,10,0,6,false,new[]{1,2,2,3,2,1});
            AncientWall(ruins,-7,-8,4,true,new[]{2,2,1,1});
            AncientWall(ruins,4,-8,4,true,new[]{1,1,2,3});
            var pillars = Group(ruins,"Broken_Pillars");
            foreach (var point in new[]{new Vector2Int(-6,5),new Vector2Int(6,5),
                        new Vector2Int(-6,-5),new Vector2Int(6,-5)})
            {
                int h = point.y>0 ? 4 : 2;
                for(int y=0;y<h;y++) AncientStone(pillars,point.x,point.y,y);
                AncientPart(pillars,"Worn_Capital",new Vector3(point.x+.5f,Surface(0)+h+.12f,point.y+.5f),
                    new Vector3(1.2f,.24f,1.2f),Quaternion.identity,null);
                Occupy(point.x,point.y);
            }
            var rubble=Group(ruins,"Fallen_Blocks");
            foreach(var p in new[]{new Vector2(-8,4),new Vector2(-7,6),new Vector2(8,5),
                    new Vector2(9,7),new Vector2(-10,-7),new Vector2(7,-7),new Vector2(-4,8)})
            {
                if(!IsLand(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y))) continue;
                AncientPart(rubble,"Fallen_Stone",new Vector3(p.x,Surface(0)+.3f,p.y),
                    new Vector3(.85f,.6f,.8f),Quaternion.Euler(0,Range(-28,28),0),null);
                Occupy(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));
            }
            BuildAncientMechanism(Group(island,"Ancient_Machine"),bronze,dark,cyan);
            BuildAncientLever(island.Find("Ancient_Machine"));
            BuildVegetationAndCollectibles(island,new RectInt(-12,3,7,7),.55f,.12f);
            // Decorative roots must not create invisible navigation blockers above the plaza.
            EndIsland(root,AncientRoot);
            Undo.CollapseUndoOperations(undo);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = root;
            AncientMachinePreview();
            ReportMissing();
            Debug.Log("[Ancient Machine] Built isolated flat island northeast of Central_Island; stone ruins and crystal mechanism. No bridges or railways.");
        }
        catch(Exception)
        {
            if(root) UnityEngine.Object.DestroyImmediate(root);
            throw;
        }
    }

    static Material AncientMaterial(string name,Color color,float metallic,bool emission=false)
    {
        string path="Assets/Settings/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat) return mat;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) throw new InvalidOperationException("URP Lit shader is missing.");
        mat=new Material(shader){name=name};
        mat.SetColor("_BaseColor",color);
        mat.SetFloat("_Metallic",metallic);
        mat.SetFloat("_Smoothness",.3f);
        if(emission){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color*1.5f);}
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    static void AncientStone(Transform parent,int x,int z,int level)
    {
        SpawnCube((level>0 && Hash(x,z,level)%5==0) ? "Cube_RockWGrass_1" : "Cube_Rock_2",
            parent,x,z,level+1);
    }

    static void AncientWall(Transform parent,int x,int z,int length,bool alongX,int[] heights)
    {
        var wall=Group(parent,$"Wall_{x}_{z}");
        for(int i=0;i<length;i++)
        {
            int px=x+(alongX?i:0),pz=z+(alongX?0:i);
            if(!IsLand(px,pz)) continue;
            for(int h=0;h<heights[i];h++) AncientStone(wall,px,pz,h);
            Occupy(px,pz);
            for(int dx=-1;dx<=1;dx++) for(int dz=-1;dz<=1;dz++) Occupy(px+dx,pz+dz);
        }
    }

    // Kitbash the existing cube mesh into mechanical pieces without modifying source prefabs.
    static GameObject AncientPart(Transform parent,string name,Vector3 center,Vector3 size,Quaternion rotation,Material material)
    {
        string path=CubeDir+"Cube_Rock_2.prefab";
        Vector3 original=MeasureSize(path);
        var holder=Group(parent,name);
        holder.localPosition=center;
        holder.localRotation=rotation;
        var piece=Spawn(path,holder,Vector3.zero);
        piece.transform.localScale=Vector3.Scale(piece.transform.localScale,
            new Vector3(size.x/original.x,size.y/original.y,size.z/original.z));
        // Temporarily remove parent rotation so the renderer center can be corrected exactly.
        var saved=holder.localRotation;
        holder.localRotation=Quaternion.identity;
        var bounds=RendererBounds(piece).Value;
        piece.transform.position+=holder.position-bounds.center;
        holder.localRotation=saved;
        if(material) foreach(var renderer in piece.GetComponentsInChildren<Renderer>())
        {
            var slots=renderer.sharedMaterials;
            for(int i=0;i<slots.Length;i++) slots[i]=material;
            renderer.sharedMaterials=slots;
        }
        return holder.gameObject;
    }

    static void AncientRing(Transform parent,string name,Vector3 center,float radius,Quaternion rotation,Material mat,int segments=28)
    {
        var ring=Group(parent,name);ring.localPosition=center;ring.localRotation=rotation;
        for(int i=0;i<segments;i++)
        {
            float a=360f*i/segments,r=a*Mathf.Deg2Rad;
            AncientPart(ring,$"Segment_{i:D2}",new Vector3(Mathf.Cos(r)*radius,Mathf.Sin(r)*radius,0),
                new Vector3(.24f,2*radius*Mathf.Sin(Mathf.PI/segments)+.025f,.3f),Quaternion.Euler(0,0,a),mat);
        }
    }

    static void BuildAncientMechanism(Transform machine,Material bronze,Material dark,Material cyan)
    {
        float y=Surface(0);
        var baseT=Group(machine,"Octagonal_Plinth");
        for(int x=-3;x<=2;x++)for(int z=-3;z<=2;z++)
        {
            if(Mathf.Abs(x+.5f)+Mathf.Abs(z+.5f)>4.2f) continue;
            AncientPart(baseT,"Foundation_Stone",new Vector3(x+.5f,y+.25f,z+.5f),
                new Vector3(.98f,.5f,.98f),Quaternion.identity,null);
        }
        AncientRing(machine,"Base_Bronze_Collar",new Vector3(0,y+.62f,0),2.15f,Quaternion.Euler(90,0,0),bronze);
        var coreCenter=new Vector3(0,y+3.15f,0);
        AncientRing(machine,"Outer_Astrolabe_Ring",coreCenter,2.6f,Quaternion.Euler(0,15,0),bronze);
        AncientRing(machine,"Inner_Tilted_Ring",coreCenter,2.15f,Quaternion.Euler(20,73,12),bronze);
        foreach(int side in new[]{-1,1})
        {
            AncientPart(machine,"Bearing_Support",new Vector3(side*2.6f,y+1.8f,0),new Vector3(.65f,2.5f,.75f),Quaternion.identity,null);
            AncientPart(machine,"Bearing_Cap",new Vector3(side*2.6f,y+3.12f,0),new Vector3(.83f,.32f,.9f),Quaternion.identity,bronze);
        }
        Vector3 crystalSize=MeasureSize(AncientCrystal);
        PlaceCentered(AncientCrystal,Group(machine,"Crystal_Core"),0,0,y+1.6f,15f,2.9f/crystalSize.y);
        for(int i=0;i<4;i++)
        {
            float a=i*90*Mathf.Deg2Rad;
            AncientPart(machine,"Energy_Channel",new Vector3(Mathf.Sin(a)*1.3f,y+.52f,Mathf.Cos(a)*1.3f),
                new Vector3(.15f,.06f,1.7f),Quaternion.Euler(0,i*90,0),cyan);
        }
        for(int g=0;g<2;g++)
        {
            var gear=Group(machine,"Exposed_Gear_"+g);
            gear.localPosition=new Vector3(g==0?-1.35f:.35f,y+.95f,-2.15f);
            float radius=g==0?.78f:.56f;
            AncientRing(gear,"Rim",Vector3.zero,radius,Quaternion.identity,bronze,16);
            for(int i=0;i<12;i++)
            {
                float a=i*30f,r=a*Mathf.Deg2Rad;
                AncientPart(gear,"Tooth",new Vector3(Mathf.Cos(r)*(radius+.12f),Mathf.Sin(r)*(radius+.12f),0),
                    new Vector3(.28f,.23f,.36f),Quaternion.Euler(0,0,a),bronze);
            }
            for(int i=0;i<4;i++) AncientPart(gear,"Spoke",Vector3.zero,new Vector3(radius*1.9f,.12f,.2f),Quaternion.Euler(0,0,i*45),dark);
            AncientPart(gear,"Axle",Vector3.zero,new Vector3(.3f,.3f,.5f),Quaternion.identity,bronze);
        }
        var socket=Group(machine,"Missing_Gear_Socket");
        socket.localPosition=new Vector3(1.8f,y+.8f,-2.05f);
        AncientRing(socket,"Empty_Socket",Vector3.zero,.43f,Quaternion.identity,dark,12);
        AncientPart(socket,"Exposed_Axle",Vector3.zero,new Vector3(.2f,.2f,.5f),Quaternion.identity,bronze);
    }

    [MenuItem("Cloud Harvest/Islands/Preview Ancient Machine Island")]
    static void AncientMachinePreview()
    {
        var root=FindRoot(AncientRoot);if(!root) return;
        Selection.activeObject=null;
        if(SceneView.lastActiveSceneView)
            SceneView.lastActiveSceneView.LookAt(root.transform.position+Vector3.up*1.5f,Quaternion.Euler(43,-18,0),22f,true);
    }
}
