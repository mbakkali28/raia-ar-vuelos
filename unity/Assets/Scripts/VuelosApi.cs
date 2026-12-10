using System.Collections;
using System.Collections.Generic;
using System.Text;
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

    // Adaptat de FastApiDemo.Start (classe): llança les corrutines de crida a l'API.
    void Start()
    {
        // PlayerPrefs: guardem l'URL de l'API (al mobil NO es 127.0.0.1, es la IP del PC)
        baseUrl = PlayerPrefs.GetString("api_url", "http://127.0.0.1:8001");
        StartCoroutine(CarregarDestinos());
    }

    public void CanviarUrl(string novaUrl)
    {
        baseUrl = novaUrl.TrimEnd('/');
        PlayerPrefs.SetString("api_url", baseUrl);
        PlayerPrefs.Save();
        // Tornem a carregar els destins amb la nova URL (esborrem els antics)
        foreach (GameObject g in destinosCreados) Destroy(g);
        destinosCreados.Clear();
        NetejarTrajectoria();
        StartCoroutine(CarregarDestinos());
    }

    // ---------- GET /destinos: un prefab per ciutat ----------
    // Adaptat de GetRequest.cs (classe): UnityWebRequest.Get + JArray/JObject.Parse (Newtonsoft).
    IEnumerator CarregarDestinos()
    {
        using (UnityWebRequest req = UnityWebRequest.Get(baseUrl + "/destinos"))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                textoInfo.text = "Error API: " + req.error;
                yield break;
            }
            JArray llista = JArray.Parse(req.downloadHandler.text);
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
    // Adaptat de StopMetroScript.OnMouseDown (MapaMetro): reacciona a la seleccio d'un punt.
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
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { textoInfo.text = req.error; yield break; }
            detalle = JObject.Parse(req.downloadHandler.text);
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
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(req.error);
                textoInfo.text = "Error API: " + req.error;
                yield break;
            }
            if (esborrarAnteriors) NetejarTrajectoria();
            JObject root = JObject.Parse(req.downloadHandler.text);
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
        // Adaptat de MapHandlerS/OpenDataScript (MapaMetro): instancies de prefab gestionades en llista.
        foreach (GameObject g in puntosTrayectoria) Destroy(g);
        puntosTrayectoria.Clear();
    }

    // ---------- POST /predecir i /registrar (JSON amb Newtonsoft + UploadHandlerRaw) ----------
    public void Predir()   { StartCoroutine(EnviarVol("/predecir")); }
    public void Registrar() { StartCoroutine(EnviarVol("/registrar")); }

    // Adaptat de PostRequest.SendPOST (classe): JObject -> UTF8 -> UploadHandlerRaw -> parse de la resposta.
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
            JObject r = JObject.Parse(req.downloadHandler.text);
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
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { textoResultado.text = req.error; yield break; }
            JArray llista = JArray.Parse(req.downloadHandler.text);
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
