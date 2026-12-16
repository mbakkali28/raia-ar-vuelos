using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Proves de PlayMode sobre les escenes reals (Assets/Scenes/Vuelos.unity i VuelosAR.unity).
// Cal l'API en marxa a 127.0.0.1:8001 per a les proves "AmbApi".
public class VuelosPlayTests
{
    IEnumerator CarregarEscena(string escena, string urlApi)
    {
        PlayerPrefs.DeleteKey("ultimo_destino");
        PlayerPrefs.SetString("api_url", urlApi);
        yield return SceneManager.LoadSceneAsync(escena, LoadSceneMode.Single);
        yield return null;
    }

    static TMP_Text Text(string nom) { return GameObject.Find(nom).GetComponent<TMP_Text>(); }

    static IEnumerator Esperar(System.Func<bool> cond, float segons = 30f)
    {
        float t = 0;
        while (!cond() && t < segons) { t += Time.unscaledDeltaTime; yield return null; }
        Assert.IsTrue(cond(), "Temps d'espera esgotat");
    }

    static object Camp(Component c, string nom)
    {
        return c.GetType().GetField(nom).GetValue(c);
    }

    static object Cridar(Component c, string metode, params object[] args)
    {
        return c.GetType().GetMethod(metode).Invoke(c, args);
    }

    static Vector3 Esfera(double lat, double lon)
    {
        System.Type geo = System.Type.GetType("GeoUtil, Assembly-CSharp", true);
        return (Vector3)geo.GetMethod("LatLonToEsfera").Invoke(null, new object[] { lat, lon, 1f });
    }

    [UnityTest]
    public IEnumerator Escena_SenseXatNiAtribucio_AmbGlobusIPanell()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return CarregarEscena("Vuelos", "http://127.0.0.1:9");
        foreach (string nom in new[] { "Atribucio", "ScrollXat", "InputXat", "BotoEnviarXat", "BotoNovaConversa", "TileMap", "MapaRoot" })
            Assert.IsNull(GameObject.Find(nom), nom + " no hauria d'existir");
        foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            StringAssert.DoesNotContain("OpenStreetMap", t.text);
        Assert.IsNull(System.Type.GetType("ClientXatApi, Assembly-CSharp"), "el client de xat s'ha d'haver esborrat");

        GameObject terra = GameObject.Find("Terra");
        Assert.IsNotNull(terra, "globus");
        Assert.Greater(terra.GetComponent<MeshFilter>().sharedMesh.vertexCount, 1000);
        Assert.IsNotNull(terra.GetComponent<MeshRenderer>().sharedMaterial.mainTexture, "textura de la Terra");
        Assert.IsNotNull(GameObject.Find("Panell"));
        Assert.IsNotNull(GameObject.Find("Nansa").GetComponent("PanellArrossegable"));
    }

    [UnityTest]
    public IEnumerator Panell_EsPlegaIEsDesplega()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return CarregarEscena("Vuelos", "http://127.0.0.1:9");
        RectTransform panell = (RectTransform)GameObject.Find("Panell").transform;
        Component arr = GameObject.Find("Nansa").GetComponent("PanellArrossegable");
        yield return Esperar(() => panell.anchoredPosition.y < -100f, 5f);   // comenca plegat
        float plegat = panell.anchoredPosition.y;
        Cridar(arr, "Obrir");
        yield return Esperar(() => Mathf.Abs(panell.anchoredPosition.y) < 0.5f, 5f);
        Cridar(arr, "Plegar");
        yield return Esperar(() => Mathf.Abs(panell.anchoredPosition.y - plegat) < 0.5f, 5f);
    }

    [UnityTest]
    public IEnumerator SenseApi_MostraErrorIObreLaConfiguracio()
    {
        LogAssert.ignoreFailingMessages = true;   // els Debug.LogError d'error de xarxa son esperats
        yield return CarregarEscena("Vuelos", "http://127.0.0.1:9");   // port sense API
        yield return Esperar(() => Text("TextoInfo").text.Contains("Error API"));
        Debug.Log("SENSE API: " + Text("TextoInfo").text);
        StringAssert.Contains("Sense connexió", Text("TextoEstat").text);
        Assert.IsNotNull(GameObject.Find("PanellConnexio"), "la configuracio de la URL ha de quedar visible");

        GameObject.Find("Gestor").SendMessage("Predir");
        yield return null;
        Assert.IsNotEmpty(Text("TextoResultado").text);
        PlayerPrefs.DeleteKey("api_url");
    }

    [UnityTest]
    public IEnumerator AmbApi_UrlSenseHttp_Connecta()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return CarregarEscena("Vuelos", "http://127.0.0.1:9");
        yield return Esperar(() => Text("TextoInfo").text.Contains("Error API"));
        // L'usuari escriu l'adreca com al navegador del mobil: sense http:// i amb espais
        GameObject.Find("Gestor").SendMessage("CanviarUrl", " 127.0.0.1:8001/ ");
        yield return Esperar(() => Text("TextoInfo").text.Contains("destinacions"));
        StringAssert.Contains("Connectat", Text("TextoEstat").text);
        Assert.AreEqual("http://127.0.0.1:8001", PlayerPrefs.GetString("api_url"));
        Assert.IsNull(GameObject.Find("PanellConnexio"), "amb connexio la configuracio s'amaga");
        PlayerPrefs.DeleteKey("api_url");
    }

    [UnityTest]
    public IEnumerator AmbApi_SeleccionarDestino_DibuixaArcIPrediu()
    {
        yield return CarregarEscena("Vuelos", "http://127.0.0.1:8001");
        yield return Esperar(() => Text("TextoInfo").text.Contains("des de MAD"));
        Debug.Log("INFO: " + Text("TextoInfo").text);

        GameObject gestor = GameObject.Find("Gestor");
        Component api = gestor.GetComponent("VuelosApi");
        int nLlista = (int)api.GetType().GetProperty("NombreDestinsLlista").GetValue(api);
        int nMarcadors = 0;
        foreach (Component d in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (d.GetType().Name == "DestinoScript") nMarcadors++;
        Assert.Greater(nMarcadors, 0);
        Assert.AreEqual(nMarcadors, nLlista, "un boto a la llista per cada destinacio");

        GameObject nyc = GameObject.Find("NEW YORK");
        Assert.IsNotNull(nyc);
        Component ds = nyc.GetComponent("DestinoScript");
        string iata = (string)Camp(ds, "iata");
        gestor.SendMessage("SeleccionarDestino", iata);
        yield return Esperar(() => Text("TextoInfo").text.Contains("km"));
        Debug.Log("INFO despres de seleccionar: " + Text("TextoInfo").text);
        StringAssert.StartsWith("MAD - ", Text("TextoInfo").text);

        LineRenderer ruta = GameObject.Find("Ruta").GetComponent<LineRenderer>();
        Assert.AreEqual(40, ruta.positionCount, "punts de l'arc");
        Assert.IsFalse(ruta.useWorldSpace);
        // primer punt a Madrid, ultim a la destinacio, mig elevat sobre la superficie
        Vector3 primer = ruta.GetPosition(0), ultim = ruta.GetPosition(39), mig = ruta.GetPosition(20);
        Assert.Greater(Vector3.Dot(primer.normalized, Esfera(40.47, -3.56)), 0.999f, "inici a MAD");
        float lat = (float)Camp(ds, "latObject"), lon = (float)Camp(ds, "lonObject");
        Assert.Greater(Vector3.Dot(ultim.normalized, Esfera(lat, lon)), 0.999f, "final a la destinacio");
        Assert.Greater(mig.magnitude, 1.05f, "l'arc s'aixeca sobre el globus");

        // El globus gira fins que la ruta queda de cara a la camera i el toc tria la ciutat
        Component control = GameObject.Find("Globus").GetComponent("GlobusControl");
        yield return new WaitForSeconds(2f);
        Assert.Less(Vector3.Dot(nyc.transform.position - GameObject.Find("Terra").transform.position, Vector3.forward), 0f,
            "NYC ha de quedar a la cara visible");
        Vector3 s = Camera.main.WorldToScreenPoint(nyc.transform.position);
        Component triat = (Component)Cridar(control, "DestinoMesProper", new Vector2(s.x + 1, s.y - 1));
        Assert.IsNotNull(triat);
        Assert.AreEqual(iata, Camp(triat, "iata"));

        // Predir amb tarifa alta i baixa
        TMP_InputField input = GameObject.Find("InputTarifa").GetComponent<TMP_InputField>();
        yield return Esperar(() => input.text != "");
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

        // Mode 2: deduir preu a partir de la cabina + color de ruta i detall per aerolinia
        TMP_Dropdown modo = GameObject.Find("DropdownModo").GetComponent<TMP_Dropdown>();
        modo.value = 1;
        yield return null;
        Assert.IsFalse(input.gameObject.activeSelf, "en mode preu s'amaga InputTarifa");
        TMP_Dropdown cabina = GameObject.Find("DropdownCabina").GetComponent<TMP_Dropdown>();
        Assert.IsTrue(cabina.gameObject.activeSelf, "en mode preu es mostra DropdownCabina");

        cabina.value = 1; // Premium
        Text("TextoResultado").text = "";
        gestor.SendMessage("Predir");
        yield return Esperar(() => Text("TextoResultado").text.Contains("rang"));
        StringAssert.StartsWith("PREMIUM:", Text("TextoResultado").text);
        Assert.AreEqual(Color.yellow, GameObject.Find("Ruta").GetComponent<LineRenderer>().material.color);
        StringAssert.Contains("Tarifa estimada per aerolínia", Text("TextoAerolineas").text);

        cabina.value = 0; // Turista
        Text("TextoResultado").text = "";
        gestor.SendMessage("Predir");
        yield return Esperar(() => Text("TextoResultado").text.Contains("rang"));
        StringAssert.StartsWith("TURISTA:", Text("TextoResultado").text);
        Assert.AreEqual(Color.cyan, GameObject.Find("Ruta").GetComponent<LineRenderer>().material.color);
    }

    [UnityTest]
    public IEnumerator Globus_SenseMirarCamera_ITocNoGira()
    {
        yield return CarregarEscena("Vuelos", "http://127.0.0.1:8001");
        yield return Esperar(() => Text("TextoInfo").text.Contains("des de MAD"));
        Component control = GameObject.Find("Globus").GetComponent("GlobusControl");
        Assert.IsFalse((bool)control.GetType().GetProperty("MirarCamera").GetValue(control));
        Quaternion abans = (Quaternion)control.GetType().GetProperty("RotacioUsuari").GetValue(control);
        GameObject.Find("Gestor").SendMessage("SeleccionarDestinoDesdeGlobus", "NYC");
        yield return new WaitForSeconds(0.5f);
        Quaternion despres = (Quaternion)control.GetType().GetProperty("RotacioUsuari").GetValue(control);
        Assert.Less(Quaternion.Angle(abans, despres), 0.01f, "tocar un punt del globus no ha de girar-lo");
    }

    [UnityTest]
    public IEnumerator EscenaAR_GlobusFillDelImageTarget_IGran()
    {
        LogAssert.ignoreFailingMessages = true;   // sense llicencia Vuforia mostra errors d'inicialitzacio (esperat)
        yield return CarregarEscena("VuelosAR", "http://127.0.0.1:9");
        GameObject globus = GameObject.Find("Globus");
        Assert.AreEqual("ImageTarget", globus.transform.parent.name);
        Assert.IsNotNull(GameObject.Find("ARCamera"));
        Assert.IsNull(GameObject.Find("Main Camera"), "ha de quedar nomes l'ARCamera");
        // diametre = 0.9 x amplada del target (abans el mapa sencer ocupava 1 target i les ciutats 0.015)
        Assert.AreEqual(0.45f, globus.transform.localScale.x, 1e-4f);
        Assert.Greater(globus.transform.localPosition.y, 0.45f, "el globus sura sobre el target");
        Assert.IsNotNull(GameObject.Find("Terra"));
        // el zoom el pot fer fins a x3
        Component control = globus.GetComponent("GlobusControl");
        Cridar(control, "CanviarZoom", 10f);
        Assert.AreEqual(0.45f * 3f, globus.transform.localScale.x, 1e-3f);
    }
}
