using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// Proves de la geometria del globus (no necessiten l'API). Reflexio sobre Assembly-CSharp com XatPlayTests.
public class GlobusTests
{
    static System.Type Geo() { return System.Type.GetType("GeoUtil, Assembly-CSharp", true); }

    static Vector3 Esfera(double lat, double lon, float radi = 1f)
    {
        return (Vector3)Geo().GetMethod("LatLonToEsfera").Invoke(null, new object[] { lat, lon, radi });
    }

    static Quaternion Mirar(double lat, double lon)
    {
        return (Quaternion)Geo().GetMethod("RotacioPerMirar").Invoke(null, new object[] { lat, lon });
    }

    static Vector2 LatLon(Vector3 p)
    {
        return (Vector2)Geo().GetMethod("EsferaToLatLon").Invoke(null, new object[] { p });
    }

    static void Igual(Vector3 esperat, Vector3 real, float tol = 1e-4f)
    {
        Assert.Less(Vector3.Distance(esperat, real), tol, "esperat " + esperat + " real " + real);
    }

    [Test]
    public void LatLonToEsfera_PuntsCardinals()
    {
        Igual(new Vector3(0, 0, -1), Esfera(0, 0));      // lat 0 lon 0 mira a la camera
        Igual(new Vector3(1, 0, 0), Esfera(0, 90));      // l'est a la dreta
        Igual(new Vector3(-1, 0, 0), Esfera(0, -90));    // l'oest a l'esquerra
        Igual(new Vector3(0, 1, 0), Esfera(90, 37));     // pol nord amunt
        Igual(new Vector3(0, -2, 0), Esfera(-90, 0, 2f), 1e-3f);
    }

    [Test]
    public void EsferaToLatLon_EsLaInversa()
    {
        double[,] punts = { { 40.47, -3.56 }, { 40.64, -73.78 }, { -33.94, 151.18 }, { 35.77, 140.39 }, { -23.4, -46.5 } };
        for (int i = 0; i < punts.GetLength(0); i++)
        {
            Vector2 ll = LatLon(Esfera(punts[i, 0], punts[i, 1], 3f));
            Assert.AreEqual(punts[i, 0], ll.x, 1e-3, "lat");
            Assert.AreEqual(punts[i, 1], ll.y, 1e-3, "lon");
        }
    }

    [Test]
    public void RotacioPerMirar_PosaLaCiutatDavantAmbElNordAmunt()
    {
        double[,] punts = { { 40.47, -3.56 }, { 40.64, -73.78 }, { -33.94, 151.18 }, { 0, 179 } };
        for (int i = 0; i < punts.GetLength(0); i++)
        {
            Quaternion q = Mirar(punts[i, 0], punts[i, 1]);
            Igual(new Vector3(0, 0, -1), q * Esfera(punts[i, 0], punts[i, 1]), 1e-3f);
            Assert.Greater((q * Vector3.up).y, 0f, "el nord ha de quedar amunt");
            Assert.AreEqual(0f, (q * Vector3.up).x, 1e-3f, "sense inclinar el globus");
        }
    }

    [Test]
    public void MallaDelGlobus_UVEquirectangular()
    {
        System.Type t = System.Type.GetType("GlobusScript, Assembly-CSharp", true);
        Mesh m = (Mesh)t.GetMethod("CrearMalla", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { 8, 16 });
        Assert.AreEqual(9 * 17, m.vertexCount);
        Assert.AreEqual(8 * 16 * 6, m.triangles.Length);
        Vector3[] v = m.vertices; Vector2[] uv = m.uv;
        for (int i = 0; i < v.Length; i++)
        {
            Assert.AreEqual(1f, v[i].magnitude, 1e-4f);
            // u = (lon + 180) / 360, v = (lat + 90) / 180
            Vector2 ll = LatLon(v[i]);
            Assert.AreEqual((ll.x + 90f) / 180f, uv[i].y, 1e-3f);
            if (Mathf.Abs(ll.x) < 89f && uv[i].x > 1e-3f && uv[i].x < 1f - 1e-3f)
                Assert.AreEqual((ll.y + 180f) / 360f, uv[i].x, 1e-3f);
        }
        // Les cares miren cap a fora: la normal de cada triangle apunta en la mateixa direccio que el seu centre
        int[] tri = m.triangles;
        for (int i = 0; i < tri.Length; i += 3)
        {
            Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) continue;   // triangles degenerats als pols
            Assert.Greater(Vector3.Dot(n, a + b + c), 0f, "triangle " + i / 3 + " girat");
        }
    }

    [Test]
    public void PuntArc_ExtremsALaSuperficieIMigElevat()
    {
        MethodInfo arc = Geo().GetMethod("PuntArc");
        Vector3 p0 = (Vector3)arc.Invoke(null, new object[] { 10.0, 20.0, 0, 40, 0.2f });
        Vector3 pm = (Vector3)arc.Invoke(null, new object[] { 10.0, 20.0, 20, 41, 0.2f });
        Vector3 pn = (Vector3)arc.Invoke(null, new object[] { 10.0, 20.0, 39, 40, 0.2f });
        Assert.AreEqual(1f, p0.magnitude, 1e-4f);
        Assert.AreEqual(1f, pn.magnitude, 1e-4f);
        Assert.AreEqual(1.2f, pm.magnitude, 1e-3f);
    }
}
