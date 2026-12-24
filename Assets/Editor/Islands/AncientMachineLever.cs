using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class IslandBuilder
{
    [MenuItem("Cloud Harvest/Islands/Add Ancient Machine Lever")]
    static void AddAncientMachineLever()
    {
        if (!CanBuild()) return;
        var island = FindRoot(AncientRoot);
        var machine = island ? island.transform.Find("Ancient_Machine") : null;
        if (!machine || machine.Find("Activation_Lever")) return;
        ClearCaches();
        MeasureCube();
        var lever = BuildAncientLever(machine);
        Undo.RegisterCreatedObjectUndo(lever.gameObject, "Add decorative machine lever");
        EditorSceneManager.MarkSceneDirty(island.scene);
        AssetDatabase.SaveAssets();
        Selection.activeObject = null;
        if (SceneView.lastActiveSceneView)
            SceneView.lastActiveSceneView.LookAt(machine.position + Vector3.up * 2f,
                Quaternion.Euler(32, -22, 0), 7.5f, true);
        Debug.Log("[Ancient Machine] Decorative activation lever added. No interaction or animation.");
    }

    static Transform BuildAncientLever(Transform machine)
    {
        var existing = machine.Find("Activation_Lever");
        if (existing) return existing;
        var bronze = AncientMaterial("Ancient_Bronze",new Color(.39f,.22f,.085f),.65f);
        var dark = AncientMaterial("Ancient_Iron",new Color(.11f,.17f,.19f),.7f);
        var grip = AncientMaterial("Ancient_Lever_Grip",new Color(.62f,.085f,.035f),.12f);
        var lever = Group(machine,"Activation_Lever");
        lever.localPosition = new Vector3(3.35f,Surface(0),-2.65f);
        AncientPart(lever,"Stone_Foot",new Vector3(0,.15f,0),
            new Vector3(1.15f,.3f,1.15f),Quaternion.identity,null);
        AncientPart(lever,"Bronze_Mount",new Vector3(0,.37f,0),
            new Vector3(.85f,.16f,.8f),Quaternion.identity,bronze);
        foreach (int side in new[]{-1,1})
        {
            AncientPart(lever,"Pivot_Bracket",new Vector3(side*.27f,.63f,0),
                new Vector3(.17f,.5f,.42f),Quaternion.identity,dark);
            AncientPart(lever,"Axle_Cap",new Vector3(side*.39f,.79f,0),
                new Vector3(.12f,.25f,.25f),Quaternion.identity,bronze);
        }
        AncientPart(lever,"Pivot_Axle",new Vector3(0,.79f,0),
            new Vector3(.82f,.15f,.15f),Quaternion.identity,bronze);
        var arm=Group(lever,"Lever_Arm");
        arm.localPosition=new Vector3(0,.79f,0);
        arm.localRotation=Quaternion.Euler(-28f,0,0);
        AncientPart(arm,"Iron_Shaft",new Vector3(0,.58f,0),
            new Vector3(.14f,1.16f,.14f),Quaternion.identity,dark);
        AncientPart(arm,"Grip_Collar",new Vector3(0,1.12f,0),
            new Vector3(.24f,.16f,.24f),Quaternion.identity,bronze);
        AncientPart(arm,"Red_T_Handle",new Vector3(0,1.28f,0),
            new Vector3(.76f,.24f,.25f),Quaternion.identity,grip);
        foreach(int side in new[]{-1,1})
            AncientPart(arm,"Handle_End",new Vector3(side*.41f,1.28f,0),
                new Vector3(.09f,.27f,.28f),Quaternion.identity,bronze);
        return lever;
    }
}
