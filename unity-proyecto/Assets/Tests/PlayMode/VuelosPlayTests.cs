using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Proves de PlayMode sobre l'escena real (Assets/Scenes/Vuelos.unity).
// Cal l'API en marxa a 127.0.0.1:8000 per a les proves "AmbApi".
public class VuelosPlayTests
{
    IEnumerator CarregarEscena(string urlApi)
    {
        PlayerPrefs.DeleteKey("ultimo_destino");
        PlayerPrefs.SetString("api_url", urlApi);
        yield return SceneManager.LoadSceneAsync("Vuelos", LoadSceneMode.Single);
        yield return null;
    }

    static TMP_Text Text(string nom) { return GameObject.Find(nom).GetComponent<TMP_Text>(); }

    static IEnumerator Esperar(System.Func<bool> cond, float segons = 30f)
    {
        float t = 0;
        while (!cond() && t < segons) { t += Time.unscaledDeltaTime; yield return null; }
        Assert.IsTrue(cond(), "Temps d'espera esgotat");
    }

    [UnityTest]
    public IEnumerator AmbApi_ClicDestino_DibuixaTrajectoria_IPrediu()
    {
        yield return CarregarEscena("http://127.0.0.1:8000");
        yield return Esperar(() => Text("TextoInfo").text.Contains("destinacions"));
        Debug.Log("INFO: " + Text("TextoInfo").text);

        // 64 tiles carregats amb textura
        int tiles = 0;
        foreach (MeshRenderer mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (mr.gameObject.name.StartsWith("TileMap") && mr.material.mainTexture != null) tiles++;
        Assert.AreEqual(64, tiles, "tiles amb textura");

        // Clic real sobre el destino NYC (el mateix OnMouseDown de DestinoScript)
        GameObject nyc = GameObject.Find("NEW YORK");
        Assert.IsNotNull(nyc);
        nyc.SendMessage("OnMouseDown");
        yield return Esperar(() => Text("TextoInfo").text.Contains("km"));
        Debug.Log("INFO despres del clic: " + Text("TextoInfo").text);

        var ruta = new System.Collections.Generic.List<Transform>();
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name.StartsWith("PuntoRuta")) ruta.Add(t);
        ruta.Sort((p, q) => p.GetSiblingIndex().CompareTo(q.GetSiblingIndex()));   // ordre de creacio
        Assert.AreEqual(40, ruta.Count, "punts de la trajectoria");
        // El primer punt es Madrid: tile (3,3) => x en (0,0.5), y en (0,0.5) aprox
        Vector3 primer = ruta[0].localPosition;
        Debug.Log("Madrid local = " + primer);
        Assert.That(primer.x, Is.InRange(0.30f, 0.50f));
        Assert.That(primer.y, Is.InRange(0.40f, 0.50f));
        // L'ultim punt es Nova York: tile (2,3): x entre -1.5 i -0.5, y entre 0 i 0.5
        Vector3 ultim = ruta[ruta.Count - 1].localPosition;
        Debug.Log("NYC local = " + ultim);
        Assert.That(ultim.x, Is.InRange(-1.5f, -0.5f));
        Assert.That(ultim.y, Is.InRange(0.0f, 0.5f));

        // Predir amb tarifa alta i baixa
        TMP_InputField input = GameObject.Find("InputTarifa").GetComponent<TMP_InputField>();
        GameObject gestor = GameObject.Find("Gestor");
        input.text = "1800";
        gestor.SendMessage("Predir");
        yield return Esperar(() => Text("TextoResultado").text.Contains("P(premium)"));
        Debug.Log("tarifa 1800 -> " + Text("TextoResultado").text);
        StringAssert.StartsWith("PREMIUM", Text("TextoResultado").text);

        Text("TextoResultado").text = "";
        input.text = "250";
        gestor.SendMessage("Predir");
        yield return Esperar(() => Text("TextoResultado").text.Contains("P(premium)"));
        Debug.Log("tarifa 250 -> " + Text("TextoResultado").text);
        StringAssert.StartsWith("TURISTA", Text("TextoResultado").text);
    }

    [UnityTest]
    public IEnumerator SenseApi_MostraMissatgeDError_SenseExcepcio()
    {
        LogAssert.ignoreFailingMessages = true;   // els Debug.LogError d'error de xarxa son esperats
        yield return CarregarEscena("http://127.0.0.1:9");   // port sense API
        yield return Esperar(() => Text("TextoInfo").text.Contains("Error API"));
        Debug.Log("SENSE API: " + Text("TextoInfo").text);

        GameObject.Find("Gestor").SendMessage("Predir");
        yield return null;
        Debug.Log("Predir sense API: " + Text("TextoResultado").text);
        Assert.IsNotEmpty(Text("TextoResultado").text);
        PlayerPrefs.DeleteKey("api_url");
    }

    [UnityTest]
    public IEnumerator EscenaAR_MapaEsFillDelImageTarget_ITumbat()
    {
        LogAssert.ignoreFailingMessages = true;   // sense llicencia Vuforia mostra errors d'inicialitzacio (esperat)
        PlayerPrefs.DeleteKey("ultimo_destino");
        PlayerPrefs.SetString("api_url", "http://127.0.0.1:8000");
        yield return SceneManager.LoadSceneAsync("VuelosAR", LoadSceneMode.Single);
        yield return null;
        yield return Esperar(() => Text("TextoInfo").text.Contains("destinacions"));

        GameObject mapa = GameObject.Find("MapaRoot");
        Assert.AreEqual("ImageTarget", mapa.transform.parent.name);
        Assert.IsNotNull(GameObject.Find("ARCamera"));
        Assert.IsNull(GameObject.Find("Main Camera"), "ha de quedar nomes l'ARCamera");
        // El mapa ha de quedar tombat sobre el target: la normal dels tiles (-Z local) apunta cap amunt
        Assert.Greater(Vector3.Dot(mapa.transform.TransformDirection(Vector3.back), Vector3.up), 0.99f);
        Assert.AreEqual(1f / 8f, mapa.transform.localScale.x, 1e-4f);
        int tiles = 0;
        foreach (Transform t in mapa.transform) if (t.name.StartsWith("TileMap")) tiles++;
        Assert.AreEqual(64, tiles);
        Debug.Log("AR OK: MapaRoot fill de ImageTarget, " + tiles + " tiles, destinacions: " + Text("TextoInfo").text);
    }
}
