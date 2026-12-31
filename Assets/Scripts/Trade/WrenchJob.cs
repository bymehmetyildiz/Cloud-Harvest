using UnityEngine;

/// <summary>İngiliz anahtarıyla yapılan iş: raydan çıkmış tren ya da bakım isteyen tren.</summary>
public interface IWrenchJob
{
    /// <summary>Hâlâ sıkılacak cıvata var mı?</summary>
    bool Broken { get; }
    /// <summary>Anahtarın bir çevrilişi.</summary>
    void Turn();
    /// <summary>Oyuncuya en yakın kenar; yükseklik sayılmaz.</summary>
    float Distance(Vector3 from, out Vector3 edge);
    /// <summary>İş bitince tozun çıktığı yer.</summary>
    Vector3 Heart { get; }
}
