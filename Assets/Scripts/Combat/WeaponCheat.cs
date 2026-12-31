#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// GEÇİCİ deneme kısayolları: K arbalet ve tüfeği verir, L çevreye üç iskelet çağırır.
/// Kendiliğinden çalışır; kaldırmak için bu dosyayı silmek yeter. Oyunun yayın sürümüne girmez.
/// </summary>
public class WeaponCheat : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin() => new GameObject("Weapon Cheat (geçici)").AddComponent<WeaponCheat>();

    int called;

    void Update()
    {
        Keyboard keys = Keyboard.current;
        PlayerCombat fight = PlayerCombat.Instance;
        if (keys == null || !fight) return;
        if (keys.kKey.wasPressedThisFrame)
        {
            if (!fight.HasShotgun) fight.ArmShotgun(); // arbaleti de açar
            Say("Deneme: arbalet ve tüfek sende.\nSağ alttaki düğmeyle değiştir.");
        }
        if (keys.lKey.wasPressedThisFrame && !fight.Down && !Mines.Inside) Call(fight);
    }

    void Call(PlayerCombat fight)
    {
        int placed = 0;
        float start = Random.value * 360;
        for (int i = 0; i < 24 && placed < 3; i++)
        {
            Vector3 at = fight.transform.position + Quaternion.Euler(0, start + i * 125, 0) * Vector3.forward * (3.5f + i % 3 * 0.5f);
            if (!WalkPaths.CanStand(at, out Vector3 spot) || Mathf.Abs(spot.y - fight.transform.position.y) > 0.8f || Skeleton.All.Exists(o => (o.transform.position - spot).magnitude < 0.9f)) continue;
            Skeleton kind = fight.Book.kinds[called++ % fight.Book.kinds.Length];
            Skeleton s = Instantiate(kind, spot, Quaternion.LookRotation(fight.transform.position - spot));
            s.Summon("Deneme", s.health); // adaların temizliğine sayılmaz, kaydedilmez
            s.coins = 0;
            placed++;
        }
        if (placed == 0) Say("Deneme: burada iskelete yer yok, açık bir yere geç.");
    }

    static void Say(string text) { if (TradeSystem.Instance) TradeSystem.Instance.UI.Toast(text); }
}
#endif
