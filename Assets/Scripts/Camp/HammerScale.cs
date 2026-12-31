using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Eski marangozun terazisi: bir ucunda uçurumun üstünde asılı sandık, öbür ucunda boş yük kefesi.
/// Kefeye konan odun ve taş sandığı kaldırır; ağırlık tam tutunca sandık kenarla aynı hizaya gelir ve açılabilir.
/// Az yükte altta, fazla yükte yukarıda kalır. Konan malzeme geri alınabilir.
/// </summary>
public class HammerScale : MonoBehaviour
{
    class Load { public CarryItem item; public float settled; }

    const int Room = 4;

    [Tooltip("Sandığı kenarla aynı hizaya getiren ağırlık")]
    public int needed = 7;
    public int stoneWeight = 3;
    [Tooltip("Bir birim odunun ağırlığı; büyük odun yığını iki birimdir")]
    public int woodWeight = 1;
    [SerializeField] Transform beam, tray, cradle;
    [Tooltip("İplerin kola bağlandığı uçlar")]
    [SerializeField] Transform trayHook, cradleHook;
    [Tooltip("Kefenin tablası ve sandığın oturduğu yer")]
    [SerializeField] Transform trayFloor;
    public Transform cradleFloor;

    readonly List<Load> loads = new List<Load>();
    float angle, speed;

    public int Weight { get { int w = 0; foreach (Load l in loads) w += WeightOf(l.item); return w; } }
    /// <summary>Sandık kenarla aynı hizada ve sallanması bitti.</summary>
    public bool Level => Weight == needed && Mathf.Abs(angle) < 1 && Mathf.Abs(speed) < 6;
    /// <summary>Sandığa neden uzanılamadığı; hizadaysa null.</summary>
    public string Blocked => Level ? null : Weight == needed ? "Sandık sallanıyor, durmasını bekle." : angle > 0 ? "Sandık çok aşağıda, uzanamıyorsun." : "Sandık çok yukarıda, uzanamıyorsun.";
    public Vector3 Tray => trayFloor.position;
    /// <summary>Kolun eğimi, derece: artı ise sandık aşağıda.</summary>
    public float Angle => angle;

    int WeightOf(CarryItem i) => i.type == CollectibleType.Stone ? stoneWeight : woodWeight * i.units;

    public bool Takes(CarryItem i) => loads.Count < Room && (i.type == CollectibleType.Stone || i.type == CollectibleType.Wood);

    /// <summary>Oyun başında kolu yüke göre, sallanmadan yerleştirir.</summary>
    public void Rest() { angle = Goal; speed = 0; Pose(); }

    public void Put(CarryItem item)
    {
        Add(item, Time.time + 0.4f);
        item.Toss(trayFloor, Spot(loads.Count - 1), false);
    }

    /// <summary>Kayıttaki malzemeyi yerinde gösterir.</summary>
    public void Restore(CarryItem item)
    {
        Add(item, 0);
        item.transform.SetParent(trayFloor);
        item.transform.localPosition = Spot(loads.Count - 1);
        item.transform.localRotation = Quaternion.identity;
        Rest();
    }

    void Add(CarryItem item, float settled)
    {
        var load = new Load { item = item, settled = settled };
        loads.Add(load);
        item.Taken = () => loads.Remove(load);
    }

    public void Store(List<SaveData.Item> list)
    {
        list.Clear();
        foreach (Load l in loads) list.Add(new SaveData.Item { prefab = SaveGame.NameOf(l.item), amount = l.item.amount });
    }

    /// <summary>İki sıra yan yana, üçüncü ve dördüncü bunların üstüne.</summary>
    Vector3 Spot(int i) => new Vector3(0, i >= 2 ? loads[i - 2].item.height : 0, i % 2 == 0 ? -0.24f : 0.24f);

    float Goal
    {
        get
        {
            int d = Weight - needed;
            return d == 0 ? 0 : d < 0 ? Mathf.Min(26, 6 - 2.9f * d) : -Mathf.Min(22, 6 + 2.9f * d);
        }
    }

    void Update()
    {
        for (int i = 0; i < loads.Count; i++)
        {
            Load l = loads[i];
            if (Time.time < l.settled) continue;
            l.item.transform.localPosition = Vector3.MoveTowards(l.item.transform.localPosition, Spot(i), Time.deltaTime * 2.5f); // alttaki alınınca üstteki iner
            bool top = i >= loads.Count - 2;
            if (l.item.Ready != top) l.item.Offer(top);
        }
        // Yay gibi: yeni yükte salınıp durulur
        float left = Mathf.Min(Time.deltaTime, 0.1f);
        for (; left > 0; left -= 0.01f)
        {
            float dt = Mathf.Min(left, 0.01f);
            speed += ((Pulled - angle) * 14 - speed * 3.4f) * dt;
            angle = Mathf.Clamp(angle + speed * dt, -23, 29);
        }
        Pose();
    }

    /// <summary>Havada uçan malzeme kefeye değene kadar kolu oynatmaz.</summary>
    float Pulled
    {
        get
        {
            foreach (Load l in loads) if (l.settled - Time.time > 0.05f) return angle;
            return Goal;
        }
    }

    void Pose()
    {
        beam.localRotation = Quaternion.Euler(0, 0, angle);
        // İpler hep dik durur, hızla sallanırken biraz savrulur
        float sway = Mathf.Clamp(speed * 0.03f, -1.5f, 1.5f);
        tray.SetPositionAndRotation(trayHook.position, transform.rotation * Quaternion.Euler(0, 0, sway));
        cradle.SetPositionAndRotation(cradleHook.position, transform.rotation * Quaternion.Euler(0, 0, sway));
    }
}
