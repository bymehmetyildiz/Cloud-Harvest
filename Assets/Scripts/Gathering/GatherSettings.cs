using System;
using UnityEngine;

public enum GatherAction { Pickaxe, Saw, Pick }

/// <summary>Toplama ayarları: Assets/Resources/GatherSettings. Vuruş sayısı, düşen eşya ve efektler buradan değişir.</summary>
[CreateAssetMenu(menuName = "Cloud Harvest/Gather Settings")]
public class GatherSettings : ScriptableObject
{
    [Serializable]
    public class Rule
    {
        public CollectibleType type;
        public GatherAction action;
        [Tooltip("Can barının bitmesi için gereken vuruş. Pick (elle toplama) için kullanılmaz.")]
        public int hits = 4;
        public CarryItem item;
        [Tooltip("Adında bu yazı geçen kaynaklar farklı eşya / vuruş sayısı kullanır.")]
        public Variant[] variants;
        public GameObject hitEffect;
        public float hitEffectScale = 0.3f;
        public GameObject breakEffect;
        public float breakEffectScale = 0.4f;
    }

    [Serializable]
    public class Variant
    {
        public string nameContains;
        public CarryItem item;
        public int hits = 4;
    }

    [Tooltip("Kaynağın kenarına bu kadar yaklaşınca buton çıkar (m).")]
    public float range = 1.1f;
    public Rule[] rules;

    [Header("Aletler")]
    public GameObject pickaxe;
    public GameObject saw;
    public Vector3 sawRotation;

    [Header("Arayüz")]
    public Sprite circle;
    public Sprite ring;
    public Sprite bar;
    public Sprite tapIcon;
    public Sprite liftIcon;
    public Sprite dropIcon;

    public Rule For(CollectibleType type) => Array.Find(rules, r => r.type == type);

    public static (CarryItem item, int hits) Result(Rule rule, Collectible source)
    {
        foreach (Variant v in rule.variants)
            if (source.name.IndexOf(v.nameContains, StringComparison.OrdinalIgnoreCase) >= 0) return (v.item, Mathf.Max(1, v.hits));
        return (rule.item, Mathf.Max(1, rule.hits));
    }
}
