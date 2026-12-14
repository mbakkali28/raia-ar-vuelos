using System.Collections;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// Client de l'API FastAPI (api.py). Nomes fa servir el que s'ha fet a classe:
// UnityWebRequest GET/POST, Newtonsoft (JObject/JArray), PlayerPrefs i prefabs.
public class VuelosApi : MonoBehaviour
{
    [Header("Mapa i prefabs")]
    [SerializeField] Transform mapaRoot;
    [SerializeField] GameObject destinoPrefab;
    [SerializeField] GameObject puntoRutaPrefab;

    [Header("UI")]
    [SerializeField] TMP_Text textoInfo;
    [SerializeField] TMP_Text textoResultado;
    [SerializeField] TMP_Dropdown dropdownAerolinea;
    [SerializeField] TMP_InputField inputTarifa;
    [SerializeField] Slider sliderMes;

    string baseUrl;
    string iataSel = "";
    string nomSel = "";    // nom de la ciutat seleccionada (ve de /destinos/{iata})
    int kmSel = 0;         // distancia (ve de /trayectoria/{iata})
    JObject detalle;
    readonly List<GameObject> puntosTrayectoria = new List<GameObject>();
    readonly List<GameObject> destinosCreados = new List<GameObject>();

    void Start()
    {
        // PlayerPrefs: guardem l'URL de l'API (al mobil NO es 127.0.0.1, es la IP del PC)
        baseUrl = NormalitzarUrl(PlayerPrefs.GetString("api_url", "http://127.0.0.1:8001"));
        if (baseUrl == "") baseUrl = "http://127.0.0.1:8001";
        StartCoroutine(CarregarDestinos());
    }

    // "100.64.1.2:8001 " -> "http://100.64.1.2:8001". El navegador del mobil afegeix http:// tot sol,
    // UnityWebRequest no: sense esquema la peticio falla encara que la mateixa adreca funcioni al navegador.
    public static string NormalitzarUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        string u = url.Trim().TrimEnd('/');
        if (!u.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase) &&
            !u.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase))
            u = "http://" + u;
        return u;
    }

    public void CanviarUrl(string novaUrl)
    {
        string u = NormalitzarUrl(novaUrl);
        if (u == "") { textoInfo.text = "Escriu la URL de l'API (ex. http://100.x.y.z:8001)"; return; }
        baseUrl = u;
        PlayerPrefs.SetString("api_url", baseUrl);
        PlayerPrefs.Save();
        // Tornem a carregar els destins amb la nova URL (esborrem els antics)
        foreach (GameObject g in destinosCreados) Destroy(g);
        destinosCreados.Clear();
        NetejarTrajectoria();
        StartCoroutine(CarregarDestinos());
    }

    // Converteix la resposta en JSON nomes si ha anat be i no es buida; si no, retorna null
    static T LlegirJson<T>(UnityWebRequest req) where T : JToken
    {
        if (req.result != UnityWebRequest.Result.Success) return null;
        string text = req.downloadHandler != null ? req.downloadHandler.text : null;
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { return JToken.Parse(text) as T; }
        catch (JsonReaderException e)
        {
            Debug.LogWarning("Resposta JSON no valida: " + e.Message);
            return null;
        }
    }

    // ---------- GET /destinos: un prefab per ciutat ----------
    IEnumerator CarregarDestinos()
    {
        using (UnityWebRequest req = UnityWebRequest.Get(baseUrl + "/destinos"))
        {
            req.timeout = 10;   // sense resposta en 10 s: error en lloc de quedar penjat
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                textoInfo.text = "Error API: " + req.error;
                yield break;
            }
            JArray llista = LlegirJson<JArray>(req);
            if (llista == null) { textoInfo.text = "Error API: resposta buida o no valida"; yield break; }
            foreach (JObject d in llista)
            {
                GameObject go = Instantiate(destinoPrefab, mapaRoot);
                DestinoScript ds = go.GetComponent<DestinoScript>();
                ds.iata = (string)d["iata"];
                ds.latObject = (float)d["lat"];
                ds.lonObject = (float)d["lon"];
                go.name = (string)d["ciudad"];
                ds.MapLocation();
                destinosCreados.Add(go);
            }
            textoInfo.text = llista.Count + " destinacions des de MAD";
            string ultim = PlayerPrefs.GetString("ultimo_destino", "");
            if (ultim != "") SeleccionarDestino(ultim);
        }
    }

    // ---------- click en un destino ----------
    public void SeleccionarDestino(string iata)
    {
        iataSel = iata;
        nomSel = iata;     // fins que arribi el detall
        kmSel = 0;
        ActualitzarInfo();
        PlayerPrefs.SetString("ultimo_destino", iata);
        StartCoroutine(CarregarDetall(iata));
        StartCoroutine(DibuixarTrajectoria(iata, Color.white, true));
    }

    IEnumerator CarregarDetall(string iata)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(baseUrl + "/destinos/" + iata))
        {
            req.timeout = 10;   // sense resposta en 10 s: error en lloc de quedar penjat
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { textoInfo.text = req.error; yield break; }
            detalle = LlegirJson<JObject>(req);
            if (detalle == null) { textoInfo.text = "Error API: resposta buida o no valida"; yield break; }
            nomSel = (string)detalle["ciudad"] + " (" + iata + ")";
            ActualitzarInfo();
            inputTarifa.text = ((float)detalle["tarifa_base"]).ToString(System.Globalization.CultureInfo.InvariantCulture);
            dropdownAerolinea.ClearOptions();
            List<string> aer = new List<string>();
            foreach (JToken a in (JArray)detalle["aerolineas"]) aer.Add((string)a);
            dropdownAerolinea.AddOptions(aer);
        }
    }

    // ---------- GET /trayectoria: igual que OpenRouteService (features -> coordinates) ----------
    IEnumerator DibuixarTrajectoria(string iata, Color color, bool esborrarAnteriors)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(baseUrl + "/trayectoria/" + iata + "?puntos=40"))
        {
            req.timeout = 10;   // sense resposta en 10 s: error en lloc de quedar penjat
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(req.error);
                textoInfo.text = "Error API: " + req.error;
                yield break;
            }
            JObject root = LlegirJson<JObject>(req);
            if (root == null) { textoInfo.text = "Error API: resposta buida o no valida"; yield break; }
            if (esborrarAnteriors) NetejarTrajectoria();
            JArray coordinates = (JArray)root["coordinates"];
            foreach (JArray pair in coordinates)
            {
                double lon = pair[0].Value<double>();
                double lat = pair[1].Value<double>();
                GameObject p = Instantiate(puntoRutaPrefab, mapaRoot);
                RoutePointScript rp = p.GetComponent<RoutePointScript>();
                rp.latObject = (float)lat;
                rp.lonObject = (float)lon;
                p.GetComponent<MeshRenderer>().material.color = color;
                rp.MapLocation();
                puntosTrayectoria.Add(p);
            }
            if (esborrarAnteriors) { kmSel = (int)root["km"]; ActualitzarInfo(); }
        }
    }

    // Les dues corrutines (detall i trajectoria) acaben en ordre indeterminat:
    // el text d'info es compon sempre aqui perque no es trepitgin.
    void ActualitzarInfo()
    {
        textoInfo.text = nomSel + (kmSel > 0 ? "  -  " + kmSel + " km" : "");
    }

    void NetejarTrajectoria()
    {
        foreach (GameObject g in puntosTrayectoria) Destroy(g);
        puntosTrayectoria.Clear();
    }

    // ---------- POST /predecir i /registrar (JSON amb Newtonsoft + UploadHandlerRaw) ----------
    public void Predir()   { StartCoroutine(EnviarVol("/predecir")); }
    public void Registrar() { StartCoroutine(EnviarVol("/registrar")); }

    IEnumerator EnviarVol(string ruta)
    {
        if (iataSel == "" || detalle == null) { textoResultado.text = "Clica primer una ciutat"; yield break; }

        // Controlem les dades de la UI abans d'enviar (si no, hi hauria excepcions)
        float tarifa;
        if (!float.TryParse(inputTarifa.text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out tarifa))
        {
            textoResultado.text = "Tarifa no valida";
            yield break;
        }
        if (dropdownAerolinea.options.Count == 0) { textoResultado.text = "Sense aerolinies"; yield break; }

        JObject json = new JObject();
        json["destino"] = iataSel;
        json["aerolinea"] = dropdownAerolinea.options[dropdownAerolinea.value].text;
        json["escalas"] = (int)detalle["escalas"];
        json["mes"] = (int)sliderMes.value;
        json["tarifa_base"] = tarifa;
        json["tasas"] = (float)detalle["tasas"];
        json["pasajeros"] = (float)detalle["pasajeros"];
        json["cuota_aerolinea"] = (float)detalle["cuota_aerolinea"];

        byte[] bodyRaw = Encoding.UTF8.GetBytes(json.ToString());
        using (UnityWebRequest req = new UnityWebRequest(baseUrl + ruta, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 20;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                textoResultado.text = "Error: " + req.error + "\n" + req.downloadHandler.text;
                yield break;
            }
            JObject r = LlegirJson<JObject>(req);
            if (r == null) { textoResultado.text = "Error: resposta buida o no valida"; yield break; }
            float prob = (float)r["prob_premium"];
            string clase = (string)r["clase"] == "PREMIUM" ? "PREMIUM" : "TURISTA";
            textoResultado.text = clase + "  P(premium) = " + (prob * 100f).ToString("F1") + " %";
        }
    }

    // ---------- GET /historial: dibuixa les trajectories dels vols registrats ----------
    public void VeureHistorial() { StartCoroutine(CarregarHistorial()); }

    IEnumerator CarregarHistorial()
    {
        using (UnityWebRequest req = UnityWebRequest.Get(baseUrl + "/historial"))
        {
            req.timeout = 10;   // sense resposta en 10 s: error en lloc de quedar penjat
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { textoResultado.text = req.error; yield break; }
            JArray llista = LlegirJson<JArray>(req);
            if (llista == null) { textoResultado.text = "Error: resposta buida o no valida"; yield break; }
            NetejarTrajectoria();
            foreach (JObject v in llista)
            {
                Color c = ((string)v["clase"]) == "PREMIUM" ? Color.yellow : Color.cyan;
                yield return DibuixarTrajectoria((string)v["destino"], c, false);
            }
            textoResultado.text = llista.Count + " vols registrats (groc = premium, blau = turista)";
        }
    }
}
