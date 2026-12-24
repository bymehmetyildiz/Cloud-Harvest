using UnityEngine;

/// <summary>
/// Karakter binanın ya da ağacın arkasında kalınca, çevresinde onunla gezen bir pencere açar.
/// HouseBuilder bina ve ağaç prefablarına ekler; sahnede kurulum gerekmez.
/// Engel kontrolü fizik kullanmaz: modelin şekli prefab üretilirken küçük hacim hücrelerine (cells) yazılır.
/// </summary>
public class FadeWhenBlocking : MonoBehaviour
{
    public const int Layers = 32; // bir sütundaki hücre sayısı (bir int'in bitleri)

    [Range(0, 1), Tooltip("Pencerenin ortasında modelin ne kadarı görünsün")] public float visible = 0.1f;
    [Tooltip("Pencerenin yarıçapı (metre)")] public float radius = 3f;
    [Tooltip("Geçiş süresi (saniye)")] public float duration = 0.25f;

    [HideInInspector] public Material[] solid, faded; // aynı sırada: normal malzeme ve saydamlaşan karşılığı
    [HideInInspector] public Vector3 origin, cellSize;
    [HideInInspector] public int sizeX, sizeZ;
    [HideInInspector] public int[] cells;

    const float Reach = 18f;
    static readonly int FadeId = Shader.PropertyToID("_Fade"), CenterId = Shader.PropertyToID("_FadeCenter");
    static Player player;
    static Camera cam;

    GeneratedBuilding building;
    MeshRenderer[] renderers;
    Material[][] originals, replacements;
    MaterialPropertyBlock block;
    float fade = 1, blockedUntil;
    bool swapped;

    public float Fade => fade;

    void Awake() => building = GetComponent<GeneratedBuilding>();

    /// <summary>İlk pencerede yapılır: sahnedeki yüzlerce ağacın çoğu buna hiç ihtiyaç duymaz.</summary>
    void Prepare()
    {
        block = new MaterialPropertyBlock();
        GameObject model = building ? building.stages[GeneratedBuilding.Complete] : gameObject;
        renderers = model.GetComponentsInChildren<MeshRenderer>(true);
        originals = new Material[renderers.Length][];
        replacements = new Material[renderers.Length][];
        for (int i = 0; i < renderers.Length; i++)
        {
            originals[i] = renderers[i].sharedMaterials;
            replacements[i] = new Material[originals[i].Length];
            for (int j = 0; j < originals[i].Length; j++)
            {
                int k = System.Array.IndexOf(solid, originals[i][j]);
                replacements[i][j] = k >= 0 ? faded[k] : originals[i][j];
            }
        }
    }

    void OnDisable() { fade = 1; blockedUntil = 0; Apply(); }

    void LateUpdate()
    {
        if (!player) player = FindFirstObjectByType<Player>();
        if (!cam) cam = Camera.main;
        if (!player || !cam) return;

        // Uzaktakiler karakteri kapatamaz
        Vector3 away = transform.position - player.transform.position;
        if (fade == 1 && away.x * away.x + away.z * away.z > Reach * Reach) return;

        // Kısa bekleme: karakter duvar kenarında yürürken pencere yanıp sönmesin
        if ((!building || building.Stage == GeneratedBuilding.Complete) && Blocks()) blockedUntil = Time.time + 0.2f;
        float target = Time.time < blockedUntil ? visible : 1;
        if (fade == 1 && target == 1) return;
        fade = Mathf.MoveTowards(fade, target, Time.deltaTime / Mathf.Max(0.01f, duration) * (1 - visible));
        Apply();
    }

    void Apply()
    {
        bool swap = fade < 0.999f;
        if (!swap && !swapped) return;
        if (renderers == null) Prepare();
        block.SetFloat(FadeId, fade);
        if (player)
        {
            Vector3 p = player.transform.position;
            block.SetVector(CenterId, new Vector4(p.x, p.y + 0.6f, p.z, radius));
        }
        for (int i = 0; i < renderers.Length; i++)
        {
            if (!renderers[i]) continue;
            if (swap != swapped) renderers[i].sharedMaterials = swap ? replacements[i] : originals[i];
            renderers[i].SetPropertyBlock(swap ? block : null);
        }
        swapped = swap;
    }

    /// <summary>Karakterin beş noktasından en az dördü kapalıysa engel sayılır; ince direkler ve gövdeler pencere açmaz.</summary>
    bool Blocks()
    {
        Vector3 feet = player.transform.position, eye = cam.transform.position;
        if (player.controller) feet.y = player.controller.bounds.min.y;
        Vector3 side = cam.transform.right * 0.25f;
        int hidden = 0;
        if (Hits(feet + Vector3.up * 0.35f, eye)) hidden++;
        if (Hits(feet + Vector3.up * 0.7f, eye)) hidden++;
        if (hidden == 0) return false;
        if (Hits(feet + Vector3.up * 1.1f, eye)) hidden++;
        if (Hits(feet + Vector3.up * 0.7f + side, eye)) hidden++;
        if (Hits(feet + Vector3.up * 0.7f - side, eye)) hidden++;
        return hidden >= 4;
    }

    bool Hits(Vector3 from, Vector3 to)
    {
        // Hücre birimine çevir; yalnızca ızgaranın içinde kalan parçayı tara
        Vector3 a = ToGrid(from), d = ToGrid(to) - a;
        float t0 = 0, t1 = 1;
        if (!Slab(a.x, d.x, sizeX, ref t0, ref t1) || !Slab(a.y, d.y, Layers, ref t0, ref t1) || !Slab(a.z, d.z, sizeZ, ref t0, ref t1)) return false;
        int steps = Mathf.CeilToInt(d.magnitude * (t1 - t0) * 2);
        for (int i = 0; i <= steps; i++)
        {
            Vector3 p = a + d * Mathf.Lerp(t0, t1, i / (float)Mathf.Max(1, steps));
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            if (x < 0 || y < 0 || z < 0 || x >= sizeX || y >= Layers || z >= sizeZ) continue;
            if ((cells[z * sizeX + x] & (1 << y)) != 0) return true;
        }
        return false;
    }

    Vector3 ToGrid(Vector3 world)
    {
        Vector3 p = transform.InverseTransformPoint(world) - origin;
        return new Vector3(p.x / cellSize.x, p.y / cellSize.y, p.z / cellSize.z);
    }

    static bool Slab(float a, float d, float size, ref float t0, ref float t1)
    {
        if (Mathf.Abs(d) < 1e-6f) return a >= 0 && a <= size;
        float n = -a / d, f = (size - a) / d;
        t0 = Mathf.Max(t0, Mathf.Min(n, f));
        t1 = Mathf.Min(t1, Mathf.Max(n, f));
        return t0 <= t1;
    }
}
