using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Kayıt dosyasının içeriği. Yeni bir sistem buraya kendi alanını ekler; eski kayıtlarda alan boş gelir.</summary>
[Serializable]
public class SaveData
{
    public const int Current = 1;

    public int version = Current;
    public PlayerPart player = new PlayerPart();
    public List<Site> sites = new List<Site>();
    [Tooltip("Bir kez toplanıp biten kaynaklar")]
    public List<string> gone = new List<string>();
    public List<Item> ground = new List<Item>();
    public QuestPart quest = new QuestPart();
    public TradePart trade = new TradePart();
    public CampPart camp = new CampPart();
    public JobPart jobs = new JobPart();
    public WeaponPart weapon = new WeaponPart();
    public FightPart fight = new FightPart();
    public NeedPart needs = new NeedPart();
    public MinePart mines = new MinePart();
    public RaidPart raids = new RaidPart();
    public BreadPart bread = new BreadPart();
    public WoodPart wood = new WoodPart();
    public MarketPart market = new MarketPart();

    [Serializable]
    public class PlayerPart
    {
        public bool saved;
        public Vector3 at;
        public float yaw;
        public string carried;
        public int carriedAmount;
        public Vector3 home;
        public List<Place> homes = new List<Place>();
    }

    [Serializable] public class Place { public string name; public Vector3 at; }
    [Serializable] public class Site { public string path; public bool repaired; public int[] delivered; }
    [Serializable] public class Item { public string prefab; public int amount; public Vector3 at; public float yaw; }
    [Serializable] public class QuestPart { public bool saved, accepted; public int index, given; public string title; }

    [Serializable]
    public class TradePart
    {
        public bool saved, wrecks;
        public int coins, earned;
        public List<Line> lines = new List<Line>();
    }

    [Serializable] public class JobPart { public bool saved, told; public int field, step, have; }
    [Serializable] public class WeaponPart { public bool saved, orders, sawFirst, told, makerTold; public string now; public List<string> made = new List<string>(); public int step, given, paid; public float heat; }
    [Serializable] public class BreadPart { public bool saved, told; public int stage; }
    [Serializable] public class WoodPart { public bool saved, owed; public int stage, given, made, blade; public float built; }
    [Serializable] public class MarketPart { public bool saved, told; public int stage, home, chased; }
    [Serializable] public class FightPart { public bool saved, armed, shotgun, second; public List<string> fallen = new List<string>(); }
    [Serializable] public class NeedPart { public bool saved; public float mood; public int met; public List<Need> states = new List<Need>(); public List<Bed> beds = new List<Bed>(); public bool hiring, keeperSeen, felling; public int cares, logs; public List<string> hands = new List<string>(); }
    [Serializable] public class Need { public string id; public bool open, warned; public int given, turn; public float left; }
    [Serializable] public class Bed { public int stage; public float age; public bool tended; }
    [Serializable] public class MinePart { public bool saved; public int arrows, power, hearts; public List<Mine> list = new List<Mine>(); }
    [Serializable] public class RaidPart { public bool saved; public float left; public int count; public string at, last; public int[] crowd = new int[3]; } // at: basılan hat; crowd: kalan minik, haydut, savaşçı
    [Serializable] public class Mine { public string id; public int cleared; public float refill; public bool owed; }
    [Serializable] public class Line { public string route; public bool hired, due; public int piled, loaded, turns; public float wear; }

    [Serializable]
    public class CampPart
    {
        public bool saved, bridgeSeen, pickaxe, saw, handle, liftFitted, hammer;
        public List<Vector3Int> crates = new List<Vector3Int>(); // x, z: kare; y: yükseklik
        public List<Item> tray = new List<Item>(); // terazinin kefesindekiler
    }
}
