using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;
using System.IO;

public static partial class IslandBuilder
{
    [System.Serializable] class RestoreRow { public string name,parent; public float x,y,z; }
    [System.Serializable] class RestoreMap { public RestoreRow[] items; }
    [MenuItem("Cloud Harvest/Islands/Restore Previous Central Island")]
    public static void RestorePreviousCentralIsland()
    {
        if(!CanBuild())return;
        var root=FindRoot("Central_Island");if(!root)return;
        var archive=root.transform.Find("Previous_Layout_Backup");if(!archive)return;
        var map=JsonUtility.FromJson<RestoreMap>(File.ReadAllText(@"C:\Users\User\Documents\Codex\2026-09-16\cl\CentralRestoreMap.json"));
        var children=new List<Transform>();foreach(Transform t in archive)children.Add(t);
        var matches=new Dictionary<Transform,Transform>();
        var groups=new HashSet<string>{"Ground","Vegetation","GroundDecor","Chests","Fences"};
        var buildings=new HashSet<string>{"MainHouse","Well","Baker_house","House","Market","LumberMill","Blacksmith"};
        foreach(var t in children)
        {
            if(groups.Contains(t.name)){matches[t]=root.transform;continue;}
            if(buildings.Contains(t.name)){matches[t]=null;continue;}
            foreach(var row in map.items)
            {
                if(row.name!=t.name || Vector3.Distance(t.position,new Vector3(row.x,row.y,row.z))>.03f)continue;
                var parent=GameObject.Find(row.parent);
                if(parent){matches[t]=parent.transform;break;}
            }
        }
        // Four resource nodes from the rejected redesign were archived while clearing water.
        // All older objects must match the pre-redesign reference before anything is changed.
        if(matches.Count<131){Debug.LogError($"[Restore] Expected at least 131 original objects, matched {matches.Count}. No changes made.");return;}
        Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Restore previous central island");
        var rejected=Group(root.transform,"Rejected_Village_Design_Backup");
        var design=root.transform.Find("Village_Design");var ground=root.transform.Find("Ground");
        if(design)Undo.SetTransformParent(design,rejected,"Archive rejected village");
        if(ground)Undo.SetTransformParent(ground,rejected,"Archive rejected ground");
        foreach(var pair in matches)Undo.SetTransformParent(pair.Key,pair.Value,"Restore original layout");
        Undo.SetTransformParent(archive,rejected,"Archive unused redesign resources");
        rejected.gameObject.SetActive(false);Undo.RegisterCreatedObjectUndo(rejected.gameObject,"Keep rejected layout backup");
        Undo.CollapseUndoOperations(undo);EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeObject=null;
        SceneView.lastActiveSceneView.LookAt(root.transform.position+new Vector3(4,0,8),Quaternion.Euler(55,0,0),32,true);
        Debug.Log($"[Restore] Restored {matches.Count} original groups, buildings and resources. Other islands and foundations preserved.");
    }
}

