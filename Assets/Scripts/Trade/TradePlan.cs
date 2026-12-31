using System;
using UnityEngine;

/// <summary>Demiryolu ticareti: hatlar, üreticiler, işçi ücretleri, seviyeler ve gemiler. Assets/Resources/TradePlan.</summary>
[CreateAssetMenu(menuName = "Cloud Harvest/Trade Plan")]
public class TradePlan : ScriptableObject
{
    [Serializable]
    public class Line
    {
        [Tooltip("Listede görünen ad")]
        public string title;
        [Tooltip("Üretici mal biriktirince çıkan yazı")]
        public string alert;
        [Tooltip("Sahnedeki WagonRoute")]
        public string route;
        [Tooltip("Bu yapı tamir edilince üretici adaya gelir")]
        public string arriveAfter;
        [Tooltip("Trenin çalışması için hepsi sağlam olmalı")]
        public string[] rails;
        [Tooltip("Rayın sonundan bu kadar önce durur (m)")]
        public float endGap = 0.9f;

        [Header("Üretim")]
        public Villager producer;
        [Tooltip("Çalıştığı ve malı biriktirdiği yer; en yakın boş yere oturtulur")]
        public Vector3 work;
        public Vector3 pile;
        public CarryItem good;
        public Sprite icon;
        [Tooltip("Bir kasanın hazırlanma süresi (sn)")]
        public float seconds = 14;

        [Header("Taşıyıcı işçi")]
        public int hireLevel = 2;
        public int hireCost = 40;
    }

    [Serializable]
    public class Resident
    {
        public Villager villager;
        [Tooltip("Bu yapı tamir edilince gelir")]
        public string arriveAfter;
        public Vector3 work;
        public Vector3 stroll;
        [Tooltip("Çalışırken bakacağı yön (derece)")]
        public float yaw;
    }

    public Line[] lines;
    [Header("Ticaret hattı olmayan köylüler")]
    public Resident[] residents;

    [Header("Tüccar ve tren")]
    public Villager trader;
    [Tooltip("Bunlardan biri tamir edilince tüccar iskeleye gelir")]
    public string[] traderAfter;
    public Villager porter;
    public GameObject loco;
    public GameObject wagon;
    public float trainSpeed = 7;
    [Tooltip("Tren bu kadar gidiş dönüşten sonra bakım ister")]
    public int careTrips = 6;

    [Header("Seviyeler: toplam kazanılan altın")]
    public int[] levels = { 0, 50, 150, 320, 600, 1000 };

    [Header("Ticaret gemileri")]
    [Tooltip("Gemiler bu seviyede gelmeye başlar. 0: hiç gelmez.")]
    public int shipLevel;
    public TradeShip[] ships;
    public Vector3 dock;
    public float dockYaw;
    [Tooltip("İki gemi arası (sn)")]
    public float shipEvery = 75;

    [Header("Simgeler")]
    public Sprite coin;
    public Sprite train;
}
