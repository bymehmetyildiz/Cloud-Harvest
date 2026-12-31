using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Raydan çıkmış trenleri istasyonlara, hurdaları adalara koyar; sonra elle taşınabilirler.</summary>
public static class StepSixMenu
{
    const string Prefab = "Assets/Models/CloudHarvest_Machines/Broken_Train.prefab";

    [MenuItem("Cloud Harvest/Village/Place Broken Trains")]
    public static void Add() { if (Place() > 0) Selection.activeGameObject = GameObject.Find("/Broken_Trains"); }

    /// <summary>Sahnede olanlara dokunmaz; konan parça sayısını döndürür.</summary>
    public static int Place()
    {
        TradePlan plan = Resources.Load<TradePlan>("TradePlan");
        JobBook book = Resources.Load<JobBook>("JobBook");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        if (!plan || !book || !prefab) return 0;
        int n = 0;
        TrainWreck[] there = Object.FindObjectsByType<TrainWreck>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < plan.lines.Length; i++)
        {
            string route = plan.lines[i].route;
            GameObject r = RepairPlan.Find(route);
            if (!r || System.Array.Exists(there, w => w.route == route)) continue;
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, Root("Broken_Trains"));
            g.name = route.Split('/')[0].Replace("_Island", "").Replace("_To_Trade_Railway", "") + "_Train";
            Pose(g.GetComponent<TrainWreck>(), r.GetComponent<WagonRoute>(), route, i % 2 == 0 ? 1 : -1);
            // Tarla istasyonundaki süs vagonla iç içe girmesin; oyun da onu zaten gizliyor
            Transform old = r.transform.parent.Find("Station/Wagon_01");
            if (old) { Undo.RecordObject(old.gameObject, "Place Broken Trains"); old.gameObject.SetActive(false); }
            n++;
        }
        if (book.scrap && !GameObject.Find("/Train_Scrap"))
            foreach (Vector3 at in book.scraps)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(book.scrap.gameObject, Root("Train_Scrap"));
                g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, at.x * 50, 0));
                n++;
            }
        if (n > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return n;
    }

    static Transform Root(string name)
    {
        GameObject g = GameObject.Find("/" + name);
        if (g) return g.transform;
        g = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(g, "Place Broken Trains");
        return g.transform;
    }

    /// <summary>Lokomotif rayda yan yatar, vagon öbür yana savrulur, teker yerde durur.</summary>
    static void Pose(TrainWreck w, WagonRoute line, string route, int side)
    {
        w.route = route;
        Train.HomePose(line, false, out Vector3 at, out Quaternion turn);
        w.transform.SetPositionAndRotation(at, turn);
        w.loco.SetPositionAndRotation(at + turn * new Vector3(side * 0.12f, 0.06f, 0), turn * Quaternion.Euler(-3, side * -7, side * -13));
        Train.HomePose(line, true, out Vector3 at2, out Quaternion turn2);
        w.wagon.SetPositionAndRotation(at2 + turn2 * new Vector3(side * -0.4f, 0.02f, 0.2f), turn2 * Quaternion.Euler(0, side * 22, side * 9));
        // Teker, tarafı boş olan yana düşer
        Vector3 spot = at;
        foreach (float x in new[] { 1.25f, -1.25f, 1.6f, -1.6f, 1f, -1f })
        {
            Vector3 p = at + turn * new Vector3(x * side, 0, 0.3f);
            if (!Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 2.2f) || hit.normal.y < 0.9f || Mathf.Abs(hit.point.y - 1) > 0.35f) continue;
            spot = hit.point;
            break;
        }
        w.wheel.SetPositionAndRotation(spot + Vector3.up * 0.06f, Quaternion.Euler(0, side * 35, 86));
    }
}
