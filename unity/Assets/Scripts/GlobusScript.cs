using System.Collections.Generic;
using UnityEngine;

// Globus terraqui 3D: genera l'esfera amb la textura de la NASA, hi posa les destinacions
// i dibuixa les rutes com a arcs. Tot penja de "Terra", que es el que gira l'usuari (GlobusControl).
public class GlobusScript : MonoBehaviour
{
    [SerializeField] Material materialTerra;
    [SerializeField] Material materialRuta;
    [SerializeField] GameObject destinoPrefab;
    [SerializeField] GameObject origenPrefab;
    [SerializeField] int segmentsLatitud = 48;
    [SerializeField] int segmentsLongitud = 96;
    [SerializeField] float ampladaRuta = 0.012f;   // en radis del globus
    [SerializeField] float alturaRuta = 0.18f;     // altura maxima de l'arc (radis)
    [SerializeField] float midaDestino = 0.035f;   // diametre del marcador (radis)

    public Transform Terra { get; private set; }

    readonly Dictionary<string, DestinoScript> destins = new Dictionary<string, DestinoScript>();
    readonly List<LineRenderer> rutes = new List<LineRenderer>();
    string seleccionat = "";

    public IEnumerable<DestinoScript> Destins { get { return destins.Values; } }

    void Awake()
    {
        GameObject terra = new GameObject("Terra", typeof(MeshFilter), typeof(MeshRenderer));
        terra.transform.SetParent(transform, false);
        terra.GetComponent<MeshFilter>().sharedMesh = CrearMalla(segmentsLatitud, segmentsLongitud);
        terra.GetComponent<MeshRenderer>().sharedMaterial = materialTerra;
        Terra = terra.transform;

        if (origenPrefab != null)
        {
            GameObject mad = Instantiate(origenPrefab, Terra);
            mad.name = "Origen MAD";
            mad.transform.localPosition = GeoUtil.LatLonToEsfera(GeoUtil.MadridLat, GeoUtil.MadridLon);
            mad.transform.localScale = Vector3.one * midaDestino * 1.3f;
        }
    }

    // Esfera UV amb costura duplicada perque la textura equirectangular no es trenqui.
    public static Mesh CrearMalla(int nLat, int nLon)
    {
        var vertexs = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int i = 0; i <= nLat; i++)
        {
            float v = (float)i / nLat;
            double lat = -90.0 + 180.0 * v;
            for (int j = 0; j <= nLon; j++)
            {
                float u = (float)j / nLon;
                double lon = -180.0 + 360.0 * u;
                vertexs.Add(GeoUtil.LatLonToEsfera(lat, lon));
                uvs.Add(new Vector2(u, v));
            }
        }
        int fila = nLon + 1;
        for (int i = 0; i < nLat; i++)
        {
            for (int j = 0; j < nLon; j++)
            {
                int a = i * fila + j, b = a + 1, c = a + fila, d = c + 1;
                // ordre horari vist des de fora (Unity)
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        }
        Mesh m = new Mesh { name = "Globus" };
        m.SetVertices(vertexs);
        m.SetUVs(0, uvs);
        m.SetTriangles(triangles, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // ---------- destinacions ----------
    public DestinoScript AfegirDestino(string iata, string ciutat, float lat, float lon)
    {
        GameObject go = Instantiate(destinoPrefab, Terra);
        go.name = ciutat;
        go.transform.localPosition = GeoUtil.LatLonToEsfera(lat, lon);
        go.transform.localScale = Vector3.one * midaDestino;
        DestinoScript ds = go.GetComponent<DestinoScript>();
        ds.iata = iata; ds.ciutat = ciutat; ds.latObject = lat; ds.lonObject = lon;
        destins[iata] = ds;
        return ds;
    }

    public DestinoScript Destino(string iata)
    {
        DestinoScript ds;
        return destins.TryGetValue(iata, out ds) ? ds : null;
    }

    public void NetejarDestins()
    {
        foreach (DestinoScript d in destins.Values) if (d != null) Destroy(d.gameObject);
        destins.Clear();
        seleccionat = "";
    }

    public void MarcarSeleccionat(string iata)
    {
        DestinoScript anterior = Destino(seleccionat);
        if (anterior != null) anterior.transform.localScale = Vector3.one * midaDestino;
        seleccionat = iata;
        DestinoScript nou = Destino(iata);
        if (nou != null) nou.transform.localScale = Vector3.one * midaDestino * 1.8f;
    }

    // ---------- rutes ----------
    // punts = (lon, lat) com venen de /trayectoria (GeoJSON)
    public LineRenderer DibuixarRuta(IList<Vector2> punts, Color color, bool esborrarAnteriors)
    {
        if (esborrarAnteriors) NetejarRutes();
        GameObject go = new GameObject("Ruta", typeof(LineRenderer));
        go.transform.SetParent(Terra, false);
        LineRenderer lr = go.GetComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.sharedMaterial = materialRuta;
        lr.material.color = color;   // instancia propia per poder tenir colors diferents
        lr.numCapVertices = 4;
        lr.positionCount = punts.Count;
        for (int i = 0; i < punts.Count; i++)
            lr.SetPosition(i, GeoUtil.PuntArc(punts[i].y, punts[i].x, i, punts.Count, alturaRuta));
        rutes.Add(lr);
        ActualitzarAmplada(lr);
        return lr;
    }

    public int NombreRutes { get { return rutes.Count; } }

    public void CanviarColorRutes(Color color)
    {
        foreach (LineRenderer lr in rutes)
            if (lr != null) lr.material.color = color;
    }

    public void NetejarRutes()
    {
        foreach (LineRenderer lr in rutes) if (lr != null) Destroy(lr.gameObject);
        rutes.Clear();
    }

    // L'amplada d'una LineRenderer no segueix l'escala: s'ajusta perque el zoom i l'AR la mantinguin proporcional.
    void LateUpdate()
    {
        foreach (LineRenderer lr in rutes) if (lr != null) ActualitzarAmplada(lr);
    }

    void ActualitzarAmplada(LineRenderer lr)
    {
        lr.widthMultiplier = ampladaRuta * Terra.lossyScale.x;
    }
}
