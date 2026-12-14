using System;
using UnityEngine;

// Coordenades geografiques sobre el globus (esfera de radi 1 centrada a l'origen local).
// Conveni: latitud 0 / longitud 0 mira cap a -Z (cap a la camera), el nord es +Y i l'est +X.
// La textura de la Terra es equirectangular: u = (lon + 180) / 360, v = (lat + 90) / 180.
public static class GeoUtil
{
    public const double MadridLat = 40.4719;
    public const double MadridLon = -3.5626;

    public static Vector3 LatLonToEsfera(double lat, double lon, float radi = 1f)
    {
        double la = lat * Math.PI / 180.0;
        double lo = lon * Math.PI / 180.0;
        return new Vector3(
            (float)(Math.Cos(la) * Math.Sin(lo)),
            (float)Math.Sin(la),
            (float)(-Math.Cos(la) * Math.Cos(lo))) * radi;
    }

    // Rotacio del globus que posa el punt (lat, lon) de cara a la camera (-Z) amb el nord amunt.
    public static Quaternion RotacioPerMirar(double lat, double lon)
    {
        return Quaternion.Euler((float)-lat, 0f, 0f) * Quaternion.Euler(0f, (float)lon, 0f);
    }

    // Inversa de LatLonToEsfera (la direccio no cal que sigui unitaria). Retorna (lat, lon) en graus.
    public static Vector2 EsferaToLatLon(Vector3 p)
    {
        Vector3 n = p.normalized;
        float lat = Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f)) * Mathf.Rad2Deg;
        float lon = Mathf.Atan2(n.x, -n.z) * Mathf.Rad2Deg;
        return new Vector2(lat, lon);
    }

    // Punt i (de n) d'un arc: el punt de la ruta (lat, lon) elevat sobre la superficie.
    // L'altura es maxima al mig de l'arc i zero als extrems.
    public static Vector3 PuntArc(double lat, double lon, int i, int n, float altura)
    {
        float t = n > 1 ? (float)i / (n - 1) : 0f;
        return LatLonToEsfera(lat, lon, 1f + altura * Mathf.Sin(Mathf.PI * t));
    }
}
