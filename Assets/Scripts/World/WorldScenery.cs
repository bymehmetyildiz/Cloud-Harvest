using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Cloud Harvest/World/Beautify World" ile üretilen manzara kökü.
/// Üretici neyi gizlediğini ve hangi ışık/sis ayarını değiştirdiğini burada saklar;
/// "Remove World Scenery" bunları geri yükler.
/// </summary>
public class WorldScenery : MonoBehaviour
{
    public List<GameObject> hiddenObjects = new List<GameObject>();

    [Header("Önceki atmosfer ayarları (geri yükleme için)")]
    public bool hasPrevious;
    public Color previousSunColor = Color.white;
    public float previousSunIntensity = 1f;
    public UnityEngine.Rendering.AmbientMode previousAmbientMode;
    public Color previousAmbientSky, previousAmbientEquator, previousAmbientGround;
    public float previousFogTop = -0.6f, previousFogDensity = 1.8f;
}
