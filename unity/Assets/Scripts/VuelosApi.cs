using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// Client de l'API FastAPI (api.py): UnityWebRequest GET/POST, Newtonsoft (JObject/JArray) i PlayerPrefs.
// Pinta les destinacions i les rutes sobre el globus 3D (GlobusScript) i omple el panell del mobil.
public class VuelosApi : MonoBehaviour
{
    const string URL_PER_DEFECTE = "http://127.0.0.1:8001";
    const int TIMEOUT_GET = 10;

    [Header("Globus")]
    [SerializeField] GlobusScript globus;
    [SerializeField] GlobusControl control;

    [Header("UI")]
    [SerializeField] PanellArrossegable panell;
    [SerializeField] TMP_Text textoInfo;
    [SerializeField] TMP_Text textoResultado;
    [SerializeField] TMP_Text textoEstat;
    [SerializeField] TMP_Text textoAerolineas;
    [SerializeField] TMP_Dropdown dropdownModo;
    [SerializeField] TMP_Dropdown dropdownCabina;
    [SerializeField] TMP_Dropdown dropdownAerolinea;
    [SerializeField] TMP_InputField inputTarifa;
    [SerializeField] Slider sliderMes;
    [SerializeField] TMP_Text etiquetaMes;
    [SerializeField] TMP_InputField inputUrl;
    [SerializeField] GameObject panellConnexio;
    [SerializeField] Transform llistaDestins;
    [SerializeField] Button plantillaDestino;

    string baseUrl;
    string iataSel = "";
    string nomSel = "";    // nom de la ciutat seleccionada (ve de /destinos/{iata})
    int kmSel = 0;         // distancia (ve de /trayectoria/{iata})
    int modoPrediccio = 0; // 0 = predir cabina per preu, 1 = deduir preu per cabina
    JObject detalle;
    int connexio = 0;      // per descartar respostes d'una connexio anterior
    readonly List<GameObject> botonsDestins = new List<GameObject>();

    void Start()
    {
        // PlayerPrefs: guardem l'URL de l'API (al mobil NO es 127.0.0.1, es la IP del PC o de Tailscale)
        baseUrl = NormalitzarUrl(PlayerPrefs.GetString("api_url", URL_PER_DEFECTE));
        if (baseUrl == "") baseUrl = URL_PER_DEFECTE;
        if (inputUrl != null) inputUrl.text = baseUrl;
        if (sliderMes != null) CanviarMes(sliderMes.value);
        CanviarModo(dropdownModo != null ? dropdownModo.value : 0);
        StartCoroutine(Connectar(baseUrl));
    }

    // "100.64.1.2:8001 " -> "http://100.64.1.2:8001". El navegador del mobil afegeix http:// tot sol,
    // UnityWebRequest no: sense esquema o amb espais/caracters invisibles del teclat mobil (p. ex. \u200B)
    // la peticio falla amb "Cannot resolve destination host" encara que la mateixa adreca funcioni al navegador.
    public static string NormalitzarUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";

        var sb = new StringBuilder(url.Length);
        foreach (char c in url)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c)) continue;
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format) continue;
            sb.Append(c == ',' ? '.' : c);
        }

        string u = sb.ToString();
        if (u.Length == 0) return "";

        // Corregeix barra simple (http:/host -> http://host)
        if (u.StartsWith("http:/", System.StringComparison.OrdinalIgnoreCase) &&
            !u.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase))
            u = u.Substring(0, 6) + "/" + u.Substring(6);
        else if (u.StartsWith("https:/", System.StringComparison.OrdinalIgnoreCase) &&
                 !u.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase))
            u = u.Substring(0, 7) + "/" + u.Substring(7);

        if (!u.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase) &&
            !u.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase))
            u = "http://" + u;

        // Treu qualsevol ruta enganxada del navegador (/estat, /destinos, /...)
        int schemeEnd = u.IndexOf("://", System.StringComparison.Ordinal);
        int pathStart = schemeEnd >= 0 ? u.IndexOf('/', schemeEnd + 3) : -1;
        if (pathStart >= 0) u = u.Substring(0, pathStart);

        return u;
    }

    // ---------- connexio ----------
    public void CanviarUrl(string novaUrl)
    {
        string u = NormalitzarUrl(novaUrl);
        if (u == "")
        {
            Estat(false, "Escriu la URL de l'API (ex. http://100.x.y.z:8001)");
            return;
        }
        baseUrl = u;
        if (inputUrl != null) inputUrl.text = u;
        PlayerPrefs.SetString("api_url", baseUrl);
        PlayerPrefs.Save();
        StartCoroutine(Connectar(baseUrl));
    }

    // Boto "Connectar": fa servir el que hi hagi escrit al camp
    public void Connectar() { CanviarUrl(inputUrl != null ? inputUrl.text : baseUrl); }

    public void AlternarConnexio()
    {
        if (panellConnexio != null) panellConnexio.SetActive(!panellConnexio.activeSelf);
    }

    IEnumerator Connectar(string url)
    {
        int id = ++connexio;
        Estat(false, "Connectant a " + url + "...");
        using (UnityWebRequest req = UnityWebRequest.Get(url + "/estat"))
        {
            req.timeout = TIMEOUT_GET;
            yield return req.SendWebRequest();
            if (id != connexio) yield break;
            if (req.result != UnityWebRequest.Result.Success)
            {
                Estat(false, "Sense connexió: " + req.error + " (" + url + ")");
                textoInfo.text = "Error API: " + req.error + "\nRevisa la URL: " + url;
                if (panellConnexio != null) panellConnexio.SetActive(true);
                yield break;
            }
        }
        Estat(true, "Connectat a " + url);
        if (panellConnexio != null) panellConnexio.SetActive(false);
        yield return CarregarDestinos(id);
    }

    void Estat(bool ok, string text)
    {
        if (textoEstat == null) return;
        textoEstat.text = (ok ? "<color=#5BE37D>" : "<color=#FF8A80>") + text + "</color>";
    }

    // Converteix la resposta en JSON nomes si ha anat be i no es buida; si no, retorna null
    static T LlegirJson<T>(UnityWebRequest req) where T : JToken
    {
        if (req.result != UnityWebRequest.Result.Success) return null;
        string text = req.downloadHandler != null ? req.downloadHandler.text : null;
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { return JToken.Parse(text) as T; }
        catch (JsonException) { return null; }
    }

    // ---------- GET /destinos: marcadors al globus + llista al panell ----------
    IEnumerator CarregarDestinos(int id)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(baseUrl + "/destinos"))
        {
            req.timeout = TIMEOUT_GET;
            yield return req.SendWebRequest();
            if (id != connexio) yield break;
            if (req.result != UnityWebRequest.Result.Success)
            {
                textoInfo.text = "Error API: " + req.error;
                yield break;
            }
            JArray llista = LlegirJson<JArray>(req);
            if (llista == null) { textoInfo.text = "Error API: resposta buida o no valida"; yield break; }

            globus.NetejarDestins();
            globus.NetejarRutes();
            foreach (GameObject b in botonsDestins) Destroy(b);
            botonsDestins.Clear();
            iataSel = ""; detalle = null;

            var ordenats = new List<JObject>();
            foreach (JObject d in llista) ordenats.Add(d);
            ordenats.Sort((a, b) => string.Compare((string)a["ciudad"], (string)b["ciudad"], System.StringComparison.Ordinal));
            foreach (JObject d in ordenats)
            {
                string iata = (string)d["iata"];
                string ciutat = (string)d["ciudad"];
                globus.AfegirDestino(iata, ciutat, (float)d["lat"], (float)d["lon"]);
                AfegirBotoDestino(iata, ciutat);
            }
            textoInfo.text = llista.Count + " destinacions des de MAD";
            string ultim = PlayerPrefs.GetString("ultimo_destino", "");
            if (ultim != "" && globus.Destino(ultim) != null) SeleccionarDestino(ultim);
        }
    }

    void AfegirBotoDestino(string iata, string ciutat)
    {
        if (plantillaDestino == null || llistaDestins == null) return;
        Button b = Instantiate(plantillaDestino, llistaDestins);
        b.name = "Destino " + iata;
        b.gameObject.SetActive(true);
        b.GetComponentInChildren<TMP_Text>().text = ciutat + "  (" + iata + ")";
        b.onClick.AddListener(() =>
        {
            SeleccionarDestino(iata);
            if (panell != null) panell.Plegar();   // amaguem el panell perque es vegi la ruta
        });
        botonsDestins.Add(b.gameObject);
    }

    public int NombreDestinsLlista { get { return botonsDestins.Count; } }

    // ---------- seleccio d'una destinacio (toc al globus o a la llista) ----------
    public void SeleccionarDestino(string iata) { SeleccionarDestinoIntern(iata, true); }

    // Toc directe sobre un punt del globus: no gira el globus per mantenir-lo estatic.
    public void SeleccionarDestinoDesdeGlobus(string iata) { SeleccionarDestinoIntern(iata, false); }

    void SeleccionarDestinoIntern(string iata, bool girarGlobus)
    {
        DestinoScript d = globus.Destino(iata);
        iataSel = iata;
        nomSel = d != null ? d.ciutat + " (" + iata + ")" : iata;
        kmSel = 0;
        detalle = null;
        ActualitzarInfo();
        textoResultado.text = "";
        if (textoAerolineas != null) textoAerolineas.text = "Carregant preus per aerolínia...";
        PlayerPrefs.SetString("ultimo_destino", iata);
        globus.MarcarSeleccionat(iata);
        if (girarGlobus && d != null && control != null)
        {
            // girem el globus perque es vegi tota la ruta: mirem el punt mig entre Madrid i la destinacio
            Vector3 mig = GeoUtil.LatLonToEsfera(GeoUtil.MadridLat, GeoUtil.MadridLon) + GeoUtil.LatLonToEsfera(d.latObject, d.lonObject);
            Vector2 ll = GeoUtil.EsferaToLatLon(mig.sqrMagnitude > 1e-6f ? mig : GeoUtil.LatLonToEsfera(d.latObject, d.lonObject));
            control.GirarCap(ll.x, ll.y);
        }
        StartCoroutine(CarregarDetall(iata));
        StartCoroutine(DibuixarTrajectoria(iata, new Color(1f, 0.85f, 0.2f), true));
    }

    IEnumerator CarregarDetall(string iata)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(baseUrl + "/destinos/" + iata))
        {
            req.timeout = TIMEOUT_GET;
            yield return req.SendWebRequest();
            if (iata != iataSel) yield break;   // l'usuari ja n'ha triat una altra
            if (req.result != UnityWebRequest.Result.Success) { textoInfo.text = "Error API: " + req.error; yield break; }
            detalle = LlegirJson<JObject>(req);
            if (detalle == null) { textoInfo.text = "Error API: resposta buida o no valida"; yield break; }
            nomSel = (string)detalle["ciudad"] + " (" + iata + ")";
            ActualitzarInfo();
            inputTarifa.text = ((float)detalle["tarifa_base"]).ToString(System.Globalization.CultureInfo.InvariantCulture);
            dropdownAerolinea.ClearOptions();
            List<string> aer = new List<string>();
            foreach (JToken a in (JArray)detalle["aerolineas"]) aer.Add((string)a);
            dropdownAerolinea.AddOptions(aer);
            MostrarPreusAerolinies(detalle["precios_aerolineas"] as JArray);
        }
    }

    void MostrarPreusAerolinies(JArray preus)
    {
        if (textoAerolineas == null) return;
        if (preus == null || preus.Count == 0)
        {
            textoAerolineas.text = "";
            return;
        }
        var sb = new StringBuilder();
        sb.AppendLine("<b>Preus mitjans per aerolínia (USD):</b>");
        foreach (JObject a in preus)
        {
            string codi = (string)a["aerolinea"];
            float mitja = a["tarifa_media"] != null ? (float)a["tarifa_media"] : 0f;
            sb.Append("• ").Append(codi).Append(": ").Append(mitja.ToString("F0", CultureInfo.InvariantCulture)).Append("$");
            if (a["tarifa_turista"] != null && a["tarifa_turista"].Type != JTokenType.Null)
                sb.Append("  (Tur: ").Append(((float)a["tarifa_turista"]).ToString("F0", CultureInfo.InvariantCulture)).Append("$");
            else
                sb.Append("  (Tur: -");
            if (a["tarifa_premium"] != null && a["tarifa_premium"].Type != JTokenType.Null)
                sb.Append(" | Prem: ").Append(((float)a["tarifa_premium"]).ToString("F0", CultureInfo.InvariantCulture)).Append("$)");
            else
                sb.Append(" | Prem: -)");
            sb.AppendLine();
        }
        textoAerolineas.text = sb.ToString().TrimEnd();
    }

    // ---------- GET /trayectoria: arc MAD -> destinacio sobre el globus ----------
    IEnumerator DibuixarTrajectoria(string iata, Color color, bool esborrarAnteriors)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(baseUrl + "/trayectoria/" + iata + "?puntos=40"))
        {
            req.timeout = TIMEOUT_GET;
            yield return req.SendWebRequest();
            if (esborrarAnteriors && iata != iataSel) yield break;
            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(req.error);
                textoInfo.text = "Error API: " + req.error;
                yield break;
            }
            JObject root = LlegirJson<JObject>(req);
            if (root == null) { textoInfo.text = "Error API: resposta buida o no valida"; yield break; }
            var punts = new List<Vector2>();
            foreach (JArray pair in (JArray)root["coordinates"])
                punts.Add(new Vector2(pair[0].Value<float>(), pair[1].Value<float>()));   // (lon, lat)
            globus.DibuixarRuta(punts, color, esborrarAnteriors);
            if (esborrarAnteriors) { kmSel = (int)root["km"]; ActualitzarInfo(); }
        }
    }

    // Les dues corrutines (detall i trajectoria) acaben en ordre indeterminat:
    // el text d'info es compon sempre aqui perque no es trepitgin.
    void ActualitzarInfo()
    {
        textoInfo.text = "MAD - " + nomSel + (kmSel > 0 ? "  |  " + kmSel + " km" : "");
    }

    public void CanviarMes(float mes)
    {
        if (etiquetaMes != null) etiquetaMes.text = "Mes: " + (int)mes;
    }

    public void CanviarModo(int modo)
    {
        modoPrediccio = modo == 1 ? 1 : 0;
        if (inputTarifa != null) inputTarifa.gameObject.SetActive(modoPrediccio == 0);
        if (dropdownCabina != null) dropdownCabina.gameObject.SetActive(modoPrediccio == 1);
    }

    // ---------- POST /predecir, /predecir_aerolineas i /registrar ----------
    public void Predir()
    {
        if (modoPrediccio == 1) StartCoroutine(DeduirPreu());
        else StartCoroutine(EnviarVol("/predecir"));
    }

    public void Registrar() { StartCoroutine(EnviarVol("/registrar")); }

    IEnumerator EnviarVol(string ruta)
    {
        if (iataSel == "" || detalle == null) { textoResultado.text = "Tria primer una ciutat"; yield break; }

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

        textoResultado.text = "Calculant...";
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
            bool esPremium = (string)r["clase"] == "PREMIUM";
            string clase = esPremium ? "PREMIUM" : "TURISTA";
            textoResultado.text = clase + "  P(premium) = " + (prob * 100f).ToString("F1") + " %"
                + (ruta == "/registrar" ? "  (registrat)" : "");
            if (globus != null) globus.CanviarColorRutes(esPremium ? Color.yellow : Color.cyan);
        }

        // En mode prediccio, avaluem totes les aerolinies del desti per mostrar detall i decidir el color global:
        // si alguna aerolinia dona PREMIUM -> groc; si totes donen TURISTA -> blau.
        if (ruta == "/predecir")
        {
            JObject jsonAer = new JObject();
            jsonAer["destino"] = iataSel;
            jsonAer["mes"] = (int)sliderMes.value;
            jsonAer["tarifa_base"] = tarifa;
            byte[] rawAer = Encoding.UTF8.GetBytes(jsonAer.ToString());
            using (UnityWebRequest reqAer = new UnityWebRequest(baseUrl + "/predecir_aerolineas", "POST"))
            {
                reqAer.uploadHandler = new UploadHandlerRaw(rawAer);
                reqAer.downloadHandler = new DownloadHandlerBuffer();
                reqAer.SetRequestHeader("Content-Type", "application/json");
                reqAer.timeout = 20;
                yield return reqAer.SendWebRequest();
                JObject ra = LlegirJson<JObject>(reqAer);
                if (ra != null)
                {
                    bool globalPremium = (string)ra["clase_global"] == "PREMIUM";
                    if (globus != null) globus.CanviarColorRutes(globalPremium ? Color.yellow : Color.cyan);
                    MostrarPrediccioAerolinies(ra["aerolineas"] as JArray, tarifa);
                }
            }
        }
    }

    IEnumerator DeduirPreu()
    {
        if (iataSel == "" || detalle == null) { textoResultado.text = "Tria primer una ciutat"; yield break; }

        int cabina = dropdownCabina != null ? dropdownCabina.value : 0;
        JObject json = new JObject();
        json["destino"] = iataSel;
        json["mes"] = (int)sliderMes.value;
        json["cabina"] = cabina;

        textoResultado.text = "Calculant preu...";
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json.ToString());
        using (UnityWebRequest req = new UnityWebRequest(baseUrl + "/predecir_aerolineas", "POST"))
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

            float pBase = (float)r["precio_base_estimado"];
            float pTotal = (float)r["precio_total_estimado"];
            float pMin = (float)r["precio_base_min"];
            float pMax = (float)r["precio_base_max"];
            string eti = cabina == 1 ? "PREMIUM" : "TURISTA";
            textoResultado.text = eti + ": ~" + pBase.ToString("F0", CultureInfo.InvariantCulture)
                + "$ base (total ~" + pTotal.ToString("F0", CultureInfo.InvariantCulture)
                + "$)  |  rang " + pMin.ToString("F0", CultureInfo.InvariantCulture)
                + "-" + pMax.ToString("F0", CultureInfo.InvariantCulture) + "$";
            if (inputTarifa != null)
                inputTarifa.text = pBase.ToString("F0", CultureInfo.InvariantCulture);
            if (globus != null)
                globus.CanviarColorRutes(cabina == 1 ? Color.yellow : Color.cyan);
            MostrarPreusEstimatsAerolinies(r["aerolineas"] as JArray, eti);
        }
    }

    void MostrarPrediccioAerolinies(JArray llista, float tarifa)
    {
        if (textoAerolineas == null || llista == null || llista.Count == 0) return;
        var sb = new StringBuilder();
        sb.Append("<b>Per aerolínia a ").Append(tarifa.ToString("F0", CultureInfo.InvariantCulture)).AppendLine("$:</b>");
        foreach (JObject a in llista)
        {
            string codi = (string)a["aerolinea"];
            bool prem = (string)a["clase"] == "PREMIUM";
            float prob = (float)a["prob_premium"] * 100f;
            float mitja = a["tarifa_media"] != null ? (float)a["tarifa_media"] : 0f;
            string col = prem ? "#FFE066" : "#66E0FF";
            sb.Append("• ").Append(codi).Append(": <color=").Append(col).Append(">")
              .Append(prem ? "PREMIUM" : "TURISTA").Append("</color> (")
              .Append(prob.ToString("F0", CultureInfo.InvariantCulture)).Append("%) | mitjana ")
              .Append(mitja.ToString("F0", CultureInfo.InvariantCulture)).AppendLine("$");
        }
        textoAerolineas.text = sb.ToString().TrimEnd();
    }

    void MostrarPreusEstimatsAerolinies(JArray llista, string etiquetaCabina)
    {
        if (textoAerolineas == null || llista == null || llista.Count == 0) return;
        var sb = new StringBuilder();
        sb.Append("<b>Tarifa estimada per aerolínia (").Append(etiquetaCabina).AppendLine("):</b>");
        foreach (JObject a in llista)
        {
            string codi = (string)a["aerolinea"];
            float pBase = (float)a["precio_base_estimado"];
            float pTot = (float)a["precio_total_estimado"];
            sb.Append("• ").Append(codi).Append(": ")
              .Append(pBase.ToString("F0", CultureInfo.InvariantCulture)).Append("$ base (")
              .Append(pTot.ToString("F0", CultureInfo.InvariantCulture)).AppendLine("$ total)");
        }
        textoAerolineas.text = sb.ToString().TrimEnd();
    }

    // ---------- GET /historial: dibuixa les rutes dels vols registrats ----------
    public void VeureHistorial() { StartCoroutine(CarregarHistorial()); }

    IEnumerator CarregarHistorial()
    {
        using (UnityWebRequest req = UnityWebRequest.Get(baseUrl + "/historial"))
        {
            req.timeout = TIMEOUT_GET;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { textoResultado.text = "Error API: " + req.error; yield break; }
            JArray llista = LlegirJson<JArray>(req);
            if (llista == null) { textoResultado.text = "Error: resposta buida o no valida"; yield break; }
            globus.NetejarRutes();
            foreach (JObject v in llista)
            {
                Color c = ((string)v["clase"]) == "PREMIUM" ? Color.yellow : Color.cyan;
                yield return DibuixarTrajectoria((string)v["destino"], c, false);
            }
            textoResultado.text = llista.Count + " vols registrats (groc = premium, blau = turista)";
            if (panell != null) panell.Plegar();
        }
    }
}
