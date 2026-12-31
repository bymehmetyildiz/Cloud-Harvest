using System.Collections.Generic;
using UnityEngine;

/// <summary>Köy bahçesinin bir parseli: tohum ekilir, sulanır, büyür, toplanır. Toplanınca filizler yeniden su bekler.</summary>
public class GardenBed : MonoBehaviour
{
    public enum Stage { Bare, Thirsty, Growing, Ripe }

    const int Side = 4;

    public Stage Now { get; private set; }
    /// <summary>En az bir kez sulandı.</summary>
    public bool Tended { get; private set; }
    public Bounds Plot { get; private set; }
    /// <summary>Ekinin boyu: 0 yeni ekildi, 1 olgun.</summary>
    public float Progress => Now == Stage.Ripe ? 1 : Now == Stage.Growing ? Mathf.Clamp01(age / seconds) : 0;

    readonly List<Transform> plants = new List<Transform>();
    float age, seconds, shown;

    public static GardenBed Create(Transform parent, Vector3 center, GameObject sprout, GameObject[] crops, float seconds)
    {
        var b = new GameObject("Garden Bed").AddComponent<GardenBed>();
        b.transform.SetParent(parent);
        b.transform.position = center;
        b.seconds = seconds;
        b.Plot = new Bounds(center, new Vector3(Side, 0.1f, Side));
        for (int i = 0; i < Side * Side; i++)
        {
            Transform p = new GameObject("Plant").transform;
            p.SetParent(b.transform);
            p.SetPositionAndRotation(center + new Vector3(i % Side - 1.5f, 0, i / Side - 1.5f), Quaternion.Euler(0, i * 137 % 360, 0));
            Instantiate(sprout, p).name = "Sprout";
            GameObject ripe = Instantiate(crops[i % Side % crops.Length], p); // her sıraya bir çeşit
            foreach (Collider c in ripe.GetComponentsInChildren<Collider>()) Destroy(c);
            b.plants.Add(p);
        }
        b.Show();
        return b;
    }

    public void Sow() { Now = Stage.Thirsty; age = 0; Show(); }

    public void Water() { Now = Stage.Growing; Tended = true; age = 0; Show(); }

    public void Harvest() => Sow();

    void Update()
    {
        if (Now != Stage.Growing) return;
        age += Time.deltaTime;
        if (age >= seconds) Now = Stage.Ripe;
        if (Now == Stage.Ripe || Mathf.Abs(age / seconds - shown) > 0.01f) Show();
    }

    void Show()
    {
        float k = shown = Now == Stage.Ripe ? 1 : Now == Stage.Growing ? age / seconds : 0;
        bool big = k > 0.35f;
        foreach (Transform p in plants)
        {
            p.gameObject.SetActive(Now != Stage.Bare);
            p.GetChild(0).gameObject.SetActive(!big);
            p.GetChild(1).gameObject.SetActive(big);
            p.localScale = Vector3.one * (big ? Mathf.Lerp(0.45f, 1, (k - 0.35f) / 0.65f) : Mathf.Lerp(1, 1.6f, k / 0.35f));
        }
    }

    public void Store(SaveData.Bed d) { d.stage = (int)Now; d.age = age; d.tended = Tended; }

    public void Restore(SaveData.Bed d) { Now = (Stage)d.stage; age = d.age; Tended = d.tended; Show(); }
}
