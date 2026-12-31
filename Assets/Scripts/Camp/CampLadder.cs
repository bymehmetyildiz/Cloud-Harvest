using UnityEngine;

/// <summary>Üç parçadan kurulan merdiven.</summary>
public class CampLadder : MonoBehaviour
{
    const float PieceHeight = 0.87f;

    public Vector3 Foot { get; private set; }
    public Vector3 Out { get; private set; }
    /// <summary>Üstte ve altta oyuncunun durduğu yerler.</summary>
    public Vector3 Top { get; private set; }
    public Vector3 Stand { get; private set; }

    [SerializeField] float height;

    public static CampLadder Create(string title, CampPlan.Climb c, GameObject model, Transform parent)
    {
        var l = new GameObject(title).AddComponent<CampLadder>();
        l.transform.SetParent(parent);
        l.transform.SetPositionAndRotation(Ground(c.foot), Quaternion.LookRotation(new Vector3(c.outward.x, 0, c.outward.z)));
        l.height = c.top - l.transform.position.y;
        l.Begin();
        float tall = (l.Top.y + 0.12f - l.Foot.y) / 3;
        for (int i = 0; i < 3; i++)
            Camp.Spawn(model, l.Foot + Vector3.up * (i * tall), l.transform.rotation, l.transform).transform.localScale = new Vector3(1, tall / PieceHeight, 1);
        return l;
    }

    /// <summary>Durulacak yerleri merdivenin sahnedeki yerinden bulur.</summary>
    public void Begin()
    {
        Foot = transform.position;
        Out = transform.forward;
        Stand = Ground(Foot + Out * 0.65f);
        Top = Ground(Foot + Vector3.up * height - Out * 0.95f);
    }

    /// <summary>Verilen noktanın altındaki zemin.</summary>
    public static Vector3 Ground(Vector3 p) =>
        Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3, ~0, QueryTriggerInteraction.Ignore) ? hit.point : p;
}
