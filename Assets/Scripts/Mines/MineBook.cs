using System;
using UnityEngine;

/// <summary>Madenler: Assets/Resources/MineBook. Odalar, dalgalar, boss ve ödüller buradan ayarlanır.</summary>
[CreateAssetMenu(menuName = "Cloud Harvest/Mine Book")]
public class MineBook : ScriptableObject
{
    public enum Gift
    {
        Arrow, // arbalet bir ok fazla atar (en çok iki)
        Power, // okların gücü artar
        Heart, // oyuncunun canı bir artar
    }

    [Serializable]
    public struct Wave { [Min(0)] public int minions, rogues, warriors, mages; }

    [Serializable]
    public class Room
    {
        [Tooltip("Odanın ortası ve yarı boyu (x, z); mağaranın kendi yerine göre")]
        public Vector2 center, half;
        [Tooltip("Odaya girilen kapı (x, z)")]
        public Vector2 gate;
        [Tooltip("Boss odasında boş bırakılır")]
        public Wave[] waves;
    }

    [Serializable]
    public class Reward { public Gift gift; [TextArea] public string text; }

    [Serializable]
    public class Mine
    {
        [Tooltip("Sahnedeki mağaranın adı; girişinki sonuna _Door eklenmiş hali")]
        public string id;
        public string title;
        public GameObject door, cave;
        public Vector3 doorAt;
        public float doorYaw;
        public Vector3 caveAt;
        [Tooltip("Sonuncusu boss odası")]
        public Room[] rooms;
        public MineBoss boss;
        [Min(1)] public int bossHealth = 50;
        [Tooltip("Sandıktaki altın")]
        public int coins = 100;
        [Tooltip("Sırayla ilk temizlemelerin hediyeleri; bitince yalnızca altın çıkar")]
        public Reward[] gifts;
        [Tooltip("Boss ilk yenildiğinde düşen, demircinin işine yarayan parça; kaybolursa girişte yeniden belirir")]
        public CarryItem trophy;
        public string trophyText;
    }

    public Mine[] mines;

    [Header("Maden temizlenince")]
    [Tooltip("Bu kadar süre sonra yeniden dolar (sn)")]
    public float refill = 480;
    [Tooltip("Her temizlemede düşmanların canı bu kadar artar (0.25 = dörtte bir)")]
    public float tougher = 0.25f;
    [Tooltip("Her temizlemede sandıktaki altın bu kadar artar")]
    public float richer = 0.2f;

    [Header("Düşmanlar")]
    public Skeleton minion;
    public Skeleton rogue, warrior, mage;

    [Header("Parçalar ve efektler")]
    public GameObject gate;
    public GameObject chest, chestOpen;
    public GameObject slamEffect;
    public float slamScale = 0.6f;
    public GameObject magicEffect;
    public float magicScale = 0.5f;
    public GameObject bossEffect;
    public float bossScale = 1;
    public GameObject rewardEffect;
    public float rewardScale = 0.7f;
    public Sprite enterIcon, chestIcon;

    [Header("İçerideki ışık")]
    [ColorUsage(false)] public Color sun = new Color(0.7f, 0.8f, 1f);
    public float sunPower = 0.85f;
    [ColorUsage(false)] public Color sky = new Color(0.3f, 0.32f, 0.44f), side = new Color(0.22f, 0.23f, 0.33f), ground = new Color(0.12f, 0.12f, 0.15f);
}
