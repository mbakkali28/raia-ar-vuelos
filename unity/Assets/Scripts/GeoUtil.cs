using System;
using UnityEngine;

// Formulas Slippy Map (les mateixes de la classe d'OSM) pero SENSE el Floor,
// perque al mapa del mon (zoom 3) la latitud ja no es lineal dins d'un sol tile.
// Els tiles estan a posicio (x - centerTileX, centerTileY - y), com a MapHandlerS.
public static class GeoUtil
{
    public static int zoom = 3;          // mapa del mon: 8 x 8 tiles
    public static int centerTileX = 3;   // tile (3,3) = on cau Madrid al zoom 3
    public static int centerTileY = 3;

    // Adaptat de StopMetroScript.MapLocation/TileToWorldPos/DrawCubeX/DrawCubeY (MapaMetro):
    // mateixa conversio lon/lat -> posicio local (x - centerTileX, centerTileY - y), sense Floor.
    public static Vector3 LatLonToLocal(double lat, double lon, float z = -0.1f)
    {
        double n = Math.Pow(2.0, zoom);
        double tx = (lon + 180.0) / 360.0 * n;
        double latRad = lat * Math.PI / 180.0;
        double ty = (1.0 - Math.Log(Math.Tan(latRad) + 1.0 / Math.Cos(latRad)) / Math.PI) / 2.0 * n;
        return new Vector3((float)(tx - centerTileX - 0.5), (float)(centerTileY - ty + 0.5), z);
    }
}
