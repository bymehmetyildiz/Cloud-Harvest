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

    public void SetStage(int stage)
    {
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
