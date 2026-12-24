using UnityEngine;

[ExecuteAlways]
public class IslandFogSettings : MonoBehaviour
{
    [Tooltip("Sis tabakasının üst sınırının dünya yüksekliği.")]
    public float topHeight = -0.6f;
    [Min(0.01f)] public float density = 1.8f;
    static readonly int FogId = Shader.PropertyToID("_CloudHarvestFog");

    void OnEnable() => Apply();
    void OnValidate() => Apply();
    void Update() => Apply();
    void OnDisable() => Shader.SetGlobalVector(FogId, Vector4.zero);
    void Apply() => Shader.SetGlobalVector(FogId,
        new Vector4(topHeight, density, 0, isActiveAndEnabled ? 1 : 0));
}
