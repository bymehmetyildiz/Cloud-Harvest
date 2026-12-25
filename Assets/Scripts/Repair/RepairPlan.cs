using System;
using UnityEngine;

/// <summary>Oyun başında yıkık olan yapılar ve tamir malzemeleri: Assets/Resources/RepairPlan.</summary>
[CreateAssetMenu(menuName = "Cloud Harvest/Repair Plan")]
public class RepairPlan : ScriptableObject
{
    [Serializable]
    public struct Cost
    {
        public CollectibleType type;
        [Min(1)] public int amount;
    }

    [Serializable]
    public class Site
    {
        public string title;
        [Tooltip("Sahnedeki yeri, ör. Farm_Island/Bridge_ToCentralIsland")]
        public string path;
        public Cost[] cost;
        [Tooltip("Yalnızca binalar: yıkık model. Köprü ve raylarda boş; parçaları eksiltilir.")]
        public Mesh ruin;
    }

    [Serializable]
    public struct Icon
    {
        public CollectibleType type;
        public Sprite sprite;
    }

    [Tooltip("İşaretlenirse her şey sağlam başlar (deneme için).")]
    public bool startRepaired;
    [Tooltip("Yapıya bu kadar yaklaşınca malzeme listesi çıkar (m).")]
    public float range = 1.8f;
    public Site[] sites;
    public Icon[] icons;
    public Sprite repairIcon;
    public GameObject hammer;
    public Vector3 hammerRotation;
    public GameObject dust;

    public Sprite IconOf(CollectibleType type) => Array.Find(icons, i => i.type == type).sprite;

    /// <summary>Sahnedeki yapıları yıkık hale getirir.</summary>
    public void Apply()
    {
        if (startRepaired) return;
        foreach (Site s in sites)
        {
            GameObject target = GameObject.Find(s.path);
            if (target) target.AddComponent<RepairSite>().Break(s, this);
            else Debug.LogWarning($"RepairPlan: sahnede '{s.path}' yok, '{s.title}' atlandı.");
        }
    }
}
