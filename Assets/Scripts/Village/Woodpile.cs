using UnityEngine;

/// <summary>Oduncunun köy için dizdiği odun yığını: her tomruk bir odundur, mobilyacı ve oyuncu buradan alır.</summary>
public class Woodpile : MonoBehaviour
{
    [Tooltip("Alttan üste, dizilme sırasıyla")]
    public GameObject[] logs;

    public int Count { get; private set; }
    public int Room => logs.Length - Count;

    void Awake() => Show();

    public void Set(int count)
    {
        Count = Mathf.Clamp(count, 0, logs.Length);
        Show();
    }

    public void Add(int count) => Set(Count + count);

    /// <summary>En çok count odun alır, alınanı döndürür.</summary>
    public int Take(int count)
    {
        int taken = Mathf.Min(count, Count);
        Set(Count - taken);
        return taken;
    }

    /// <summary>En üstteki odunun yeri.</summary>
    public Vector3 Top => logs[Mathf.Clamp(Count - 1, 0, logs.Length - 1)].transform.position;

    void Show() { for (int i = 0; i < logs.Length; i++) logs[i].SetActive(i < Count); }
}
