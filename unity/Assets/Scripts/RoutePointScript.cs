using UnityEngine;

// Prefab (esfera petita) que representa un punt de la trajectoria.
// Mateix nom i mateixa idea que RoutePointScript de la classe (OpenRouteService).
public class RoutePointScript : MonoBehaviour
{
    [SerializeField] public float latObject;
    [SerializeField] public float lonObject;

    public void MapLocation()
    {
        this.transform.localPosition = GeoUtil.LatLonToLocal(latObject, lonObject);
    }

    public void Show() { GetComponent<MeshRenderer>().enabled = true; }
    public void Hide() { GetComponent<MeshRenderer>().enabled = false; }
}
