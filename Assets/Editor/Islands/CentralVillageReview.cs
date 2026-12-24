using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.IO;

public static partial class IslandBuilder
{
    [MenuItem("Cloud Harvest/Islands/Polish Central Village")]
    public static void PolishCentralVillage()
    {
        var root=FindRoot("Central_Island");if(!root)return;
        var design=root.transform.Find("Village_Design");if(!design)return;
        var archive=root.transform.Find("Previous_Layout_Backup");
        var candidates=new System.Collections.Generic.HashSet<GameObject>();
        foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if(r.transform.IsChildOf(root.transform))continue;
            var instance=PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
            if(!instance)continue;
            string n=instance.name.ToLowerInvariant();
            if(!(n.Contains("firewood")||n.Contains("rock")||n.Contains("mushroom")||n.Contains("tree")))continue;
            Vector3 p=root.transform.InverseTransformPoint(r.bounds.center);
            if(p.x>=-16 && p.x<=26 && p.z>=-11 && p.z<=28 && p.y>-1 && p.y<8)candidates.Add(instance);
        }
        foreach(var item in candidates) Undo.SetTransformParent(item.transform,archive,"Remove previous scattered resources");
        var waterBounds=new System.Collections.Generic.List<Bounds>();
        foreach(Transform water in design.Find("Fishing_Lakes"))
        {
            var b=RendererBounds(water.gameObject);if(!b.HasValue)continue;
            Undo.RecordObject(water,"Lower water surface");
            water.position+=Vector3.up*(root.transform.position.y+.8f-b.Value.max.y);
            PrefabUtility.RecordPrefabInstancePropertyModifications(water);
            waterBounds.Add(RendererBounds(water.gameObject).Value);
        }
        foreach(Transform tile in root.transform.Find("Ground"))
        {
            if(!HubLake(tile.localPosition.x,tile.localPosition.z))continue;
            Undo.RecordObject(tile,"Lower lake bed");
            var p=tile.localPosition;p.y=-.35f;tile.localPosition=p;
            PrefabUtility.RecordPrefabInstancePropertyModifications(tile);
        }
        int removed=0,metal=0;
        foreach(var resource in Object.FindObjectsByType<Collectible>(FindObjectsSortMode.None))
        {
            var b=RendererBounds(resource.gameObject);if(!b.HasValue)continue;
            bool overlaps=false;
            foreach(var wet in waterBounds)
                if(b.Value.min.x<wet.max.x && b.Value.max.x>wet.min.x && b.Value.min.z<wet.max.z && b.Value.max.z>wet.min.z) {overlaps=true;break;}
            if(overlaps) { Undo.SetTransformParent(resource.transform,archive,"Keep resources off water");removed++; }
            else if(resource.transform.IsChildOf(design) && resource.collectibleType==CollectibleType.Metal)metal++;
        }
        Debug.Log($"[VillageWaterCheck] Surface=.80, ground=1.00, lake bed=.65. Removed overlapping resources={removed}; dry-land metal nodes={metal}.");
        var homes=design.Find("03_Settlement_Completed");
        if(homes.childCount<3)
        {
            var house=PlaceCentered(BldDir+"House.FBX",homes,11.5f,24.5f,1,180,FitScale(BldDir+"House.FBX",4));
            Undo.RegisterCreatedObjectUndo(house,"Complete reserved dwelling");
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[VillagePolish] Archived {candidates.Count} old resources belonging to outside groups; checked three settlement buildings.");
        ReviewCentralVillage();
    }
    [MenuItem("Cloud Harvest/Islands/Review Central Village")]
    public static void ReviewCentralVillage()
    {
        var root=FindRoot("Central_Island");if(!root)return;
        var design=root.transform.Find("Village_Design");if(!design)return;
        var preview=design.GetComponent<VillageLayoutPreview>();if(!preview)return;
        var go=new GameObject("Temporary_Village_Preview_Camera");
        var cam=go.AddComponent<Camera>();
        cam.orthographic=true;cam.orthographicSize=29;cam.nearClipPlane=.1f;cam.farClipPlane=250;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.75f,.85f,.93f);
        var target=root.transform.position+new Vector3(4,0,8);
        cam.transform.position=target+new Vector3(10,65,-52);cam.transform.LookAt(target);
        cam.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        var rt=new RenderTexture(1500,1500,24);cam.targetTexture=rt;
        string folder=@"C:\Users\User\Documents\Codex\2026-09-16\cl";
        bool wasInitial=preview.construction.activeSelf;
        try
        {
            preview.Initial(); SaveHubImage(cam,rt,Path.Combine(folder,"central-village-initial.png"));
            preview.Settled(); SaveHubImage(cam,rt,Path.Combine(folder,"central-village-settled.png"));
        }
        finally
        {
            if(wasInitial)preview.Initial();else preview.Settled();
            cam.targetTexture=null;Object.DestroyImmediate(go);rt.Release();Object.DestroyImmediate(rt);
        }
        Selection.activeObject=null;
        SceneView.lastActiveSceneView.LookAt(target,Quaternion.Euler(55,0,0),32,true);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[VillageReview] Initial and settled layout previews rendered. Initial state restored.");
    }
    static void SaveHubImage(Camera cam,RenderTexture rt,string path)
    {
        cam.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
        File.WriteAllBytes(path,tex.EncodeToPNG());RenderTexture.active=previous;Object.DestroyImmediate(tex);
    }
}
