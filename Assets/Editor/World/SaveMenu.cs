using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Kaydı editörden yönetme: Cloud Harvest/Save.</summary>
public static class SaveMenu
{
    const string Root = "Cloud Harvest/Save/", Use = Root + "Use Save In Editor";

    [MenuItem(Use)]
    static void Toggle() => EditorPrefs.SetBool(SaveGame.EditorOff, !EditorPrefs.GetBool(SaveGame.EditorOff));

    [MenuItem(Use, true)]
    static bool ToggleShown()
    {
        Menu.SetChecked(Use, !EditorPrefs.GetBool(SaveGame.EditorOff));
        return !Application.isPlaying;
    }

    [MenuItem(Root + "Start New Game")]
    static void New()
    {
        if (!File.Exists(SaveGame.DefaultPath)) { Debug.Log("[Save] Kayıt yok, oyun zaten baştan başlar."); return; }
        if (!EditorUtility.DisplayDialog("Yeni oyun", "Bu bilgisayardaki kayıt silinecek ve oyun baştan başlayacak. Geri alınamaz.", "Kaydı sil", "Vazgeç")) return;
        File.Delete(SaveGame.DefaultPath);
        File.Delete(SaveGame.DefaultPath + ".bak");
        Debug.Log("[Save] Kayıt silindi.");
    }

    [MenuItem(Root + "Start New Game", true)]
    static bool Stopped() => !Application.isPlaying;

    [MenuItem(Root + "Show Save File")]
    static void Show() => EditorUtility.RevealInFinder(File.Exists(SaveGame.DefaultPath) ? SaveGame.DefaultPath : Application.persistentDataPath);
}
