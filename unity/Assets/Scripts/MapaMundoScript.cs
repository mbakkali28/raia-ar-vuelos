using UnityEngine;

// Adaptat de MapHandlerS (MapaMetro): carrega els tiles d'Assets/Resources/TilesMundo/3/x-y.png
// i els instancia amb el prefab TileMap. Tots els tiles son fills de "mapaRoot".
public class MapaMundoScript : MonoBehaviour
{
    [SerializeField] GameObject tileMapPrefab;
    [SerializeField] Transform mapaRoot;

    // Adaptat de MapHandlerS.Start/LoadRowFromFile (MapaMetro): Instantiate(tileMapPrefab),
    // posicio (x - centerTileX, centerTileY - y) i textura amb Resources.Load<Texture2D>.
    void Start()
    {
        int n = 1 << GeoUtil.zoom;   // 8 tiles per costat
        for (int x = 0; x < n; x++)
        {
            for (int y = 0; y < n; y++)
            {
                GameObject tile = Instantiate(tileMapPrefab, mapaRoot);
                tile.transform.localPosition = new Vector3(x - GeoUtil.centerTileX, GeoUtil.centerTileY - y, 0);
                string nameFile = "TilesMundo/" + GeoUtil.zoom + "/" + x + "-" + y;
                tile.GetComponent<MeshRenderer>().material.mainTexture = Resources.Load<Texture2D>(nameFile);
            }
        }
    }
}
