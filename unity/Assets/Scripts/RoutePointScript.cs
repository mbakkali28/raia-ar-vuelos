using UnityEngine;

// Prefab (esfera petita) que representa un punt de la trajectoria.
// Mateix nom i mateixa idea que RoutePointScript de la classe (OpenRouteService).
public class RoutePointScript : MonoBehaviour
{
    [SerializeField] public float latObject;
    [SerializeField] public float lonObject;

    // Adaptat de StopMetroScript.MapLocation (MapaMetro): col·loca el punt segons lat/lon.
    public void MapLocation()
    {
        this.transform.localPosition = GeoUtil.LatLonToLocal(latObject, lonObject);
    }

    // Adaptat de StopMetroScript.Show/Hide (MapaMetro).
    public void Show() { GetComponent<MeshRenderer>().enabled = true; }
    public void Hide() { GetComponent<MeshRenderer>().enabled = false; }
}
