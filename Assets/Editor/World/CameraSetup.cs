using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Karakteri izleyen kameranın ayarları: uzak kamera + dar mercek, binalar ekran kenarında yamulmaz.</summary>
public static class CameraSetup
{
    const float FieldOfView = 45f, Pitch = 45f, Damping = 0.5f;
    static readonly Vector3 Offset = new Vector3(0, 9, -9);

    [MenuItem("Cloud Harvest/World/Apply Camera Settings")]
    static void Menu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorUtility.DisplayDialog("Kamera", Apply()
            ? "Kamera ayarları uygulandı.\n\nGeri almak için Ctrl+Z, saklamak için Ctrl+S."
            : "Sahnede CinemachineFollow bileşenli bir CinemachineCamera bulunamadı.", "Tamam");
    }

    public static bool Apply()
    {
        var follow = Object.FindFirstObjectByType<CinemachineFollow>();
        var vcam = follow ? follow.GetComponent<CinemachineCamera>() : null;
        if (!vcam) return false;

        Undo.RecordObjects(new Object[] { vcam, follow, vcam.transform }, "Apply camera settings");
        vcam.Lens.FieldOfView = FieldOfView;
        follow.FollowOffset = Offset;
        follow.TrackerSettings.PositionDamping = Vector3.one * Damping;
        vcam.transform.rotation = Quaternion.Euler(Pitch, 0, 0);
        if (vcam.Follow) vcam.transform.position = vcam.Follow.position + Offset;
        EditorUtility.SetDirty(vcam);
        EditorUtility.SetDirty(follow);
        EditorSceneManager.MarkSceneDirty(vcam.gameObject.scene);
        return true;
    }
}
