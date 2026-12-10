using UnityEngine;

// Prefab (esfera/cub amb Collider) de cada ciutat de destinacio.
// Com StopMetroScript: OnMouseDown (cal Collider al mateix GameObject).
public class DestinoScript : MonoBehaviour
{
    [SerializeField] public string iata;
    [SerializeField] public float latObject;
    [SerializeField] public float lonObject;

    // Adaptat de StopMetroScript.MapLocation (MapaMetro): col·loca el prefab segons lat/lon.
    public void MapLocation()
    {
        this.transform.localPosition = GeoUtil.LatLonToLocal(latObject, lonObject);
    }

    // Adaptat de StopMetroScript.OnMouseDown (MapaMetro): clic sobre el prefab.
    private void OnMouseDown()
    {
        VuelosApi api = FindFirstObjectByType<VuelosApi>();
        if (api != null) api.SeleccionarDestino(iata);
    }
}
