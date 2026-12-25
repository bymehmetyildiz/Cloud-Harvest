using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// HouseBuilder'ın ürettiği bina. İnşaat aşamasını ve hareketli parçaları oyun kodundan yönetmek için:
/// building.SetStage(0) temel ve karkas, 1 duvarlar, 2 tamamlanmış bina; building.SetRunning(false) parçaları durdurur.
/// </summary>
public class GeneratedBuilding : MonoBehaviour
{
    public const int Complete = 2;

    [Tooltip("0: temel + karkas, 1: duvarlar, 2: tamamlanmış")] public GameObject[] stages;
    [Tooltip("Bu binanın yerine geçtiği, gizlenmiş eski modeller")] public List<GameObject> replaced = new List<GameObject>();
    [Tooltip("Kapının önü; ileri yönü dışarı bakar. Karakteri kapıya yürütmek için de kullanılabilir")] public Transform entrance;
    [Tooltip("Bu bina için yeri değiştirilen sahne eşyaları")] public List<MovedProp> movedProps = new List<MovedProp>();

    [System.Serializable]
    public struct MovedProp { public Transform prop; public Vector3 from; }

    public int Stage { get; private set; } = Complete;

    public const int Ruined = -1;
    GameObject ruin;

    /// <summary>Yıkık hali gösterir; SetStage çağrılınca kalkar.</summary>
    public void ShowRuin(Mesh mesh)
    {
        Transform whole = stages[Complete].transform;
        ruin = new GameObject("Ruin", typeof(MeshFilter), typeof(MeshRenderer));
        ruin.transform.SetParent(whole.parent, false);
        ruin.transform.SetLocalPositionAndRotation(whole.localPosition, whole.localRotation);
        ruin.transform.localScale = whole.localScale;
        ruin.GetComponent<MeshFilter>().sharedMesh = mesh;
        ruin.GetComponent<MeshRenderer>().sharedMaterials = whole.GetComponent<MeshRenderer>().sharedMaterials;
        Stage = Ruined;
        foreach (GameObject s in stages) if (s) s.SetActive(false);
    }

    public void SetStage(int stage)
    {
        if (ruin) Destroy(ruin);
        Stage = Mathf.Clamp(stage, 0, stages.Length - 1);
        for (int i = 0; i < stages.Length; i++) if (stages[i]) stages[i].SetActive(i == Stage);
    }

    public void SetRunning(bool running)
    {
        foreach (MovingPart p in GetComponentsInChildren<MovingPart>(true)) p.Running = running;
    }

    [ContextMenu("Aşama 0 - Temel ve karkas")] void Stage0() => SetStage(0);
    [ContextMenu("Aşama 1 - Duvarlar")] void Stage1() => SetStage(1);
    [ContextMenu("Aşama 2 - Tamamlanmış")] void Stage2() => SetStage(2);
}
