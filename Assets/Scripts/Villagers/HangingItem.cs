using UnityEngine;

/// <summary>Elden sarkan eşyayı (sepet gibi) kol nasıl dönerse dönsün dik tutar. El yuvası kemiğine takılır.</summary>
public class HangingItem : MonoBehaviour
{
    [Tooltip("Kemiğin, eşyanın altına bakan yerel yönü")]
    public Vector3 localDown = Vector3.right;

    void LateUpdate()
    {
        transform.rotation = Quaternion.FromToRotation(transform.rotation * localDown, Vector3.down) * transform.rotation;
    }
}
