using UnityEngine;

// Layout previews only: quest completion and inventory will drive these references later.
public class VillageLayoutPreview : MonoBehaviour
{
    public GameObject construction, completedTownHall, futureBuildings, futureResidents;
    [ContextMenu("Preview / Initial construction")]
    public void Initial()
    {
        construction.SetActive(true); completedTownHall.SetActive(false);
        futureBuildings.SetActive(false); futureResidents.SetActive(false);
    }
    [ContextMenu("Preview / Settled village")]
    public void Settled()
    {
        construction.SetActive(false); completedTownHall.SetActive(true);
        futureBuildings.SetActive(true); futureResidents.SetActive(true);
    }
}
