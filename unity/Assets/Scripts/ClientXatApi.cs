using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// Estructura de les dades que envia Unity (POST /xat). Mateixes classes que XatIA de classe.
[System.Serializable]
public class Missatge
{
    public string role;
    public string content;
}

[System.Serializable]
public class EntradaXat
{
    public List<Missatge> missatges;
}

// Estructura de les dades que retorna FastAPI.
[System.Serializable]
public class RespostaXat
{
    public string resposta;
}

[System.Serializable]
public class ErrorAPI
{
    public string detail;
}

// Client de l'assistent Ollama (ClientXatAPI.cs de classe, XatIA) adaptat al projecte:
// JsonUtility + UnityWebRequest + UploadHandlerRaw + corrutina, igual que el xat de classe.
// L'URL base es la mateixa que fa servir VuelosApi (PlayerPrefs "api_url").
public class ClientXatApi : MonoBehaviour
{
    public TMP_InputField campPregunta;
    public Button botoEnviar;
    public TMP_Text textConversa;
    public Button botoNovaConversa;
    public TMP_Text textoResultado;   // opcional: la prediccio que es veu a la pantalla

    // Historial que s'envia a FastAPI.
    private List<Missatge> historial = new List<Missatge>();
    // El que es veu per pantalla.
    private List<string> conversa = new List<string>();

    private bool esperant = false;
    private string avis = "";
    private string estatServidor = "";

    private static string BaseUrl()
    {
        return PlayerPrefs.GetString("api_url", "http://127.0.0.1:8001").TrimEnd('/');
    }

    private void Start()
    {
        // Una unica consulta en comencar (no a Update(), es repetiria a cada fotograma).
        StartCoroutine(ConsultarEstat());
    }

    // JSON del contracte {"missatges":[{"role","content"}]} (JsonUtility, com a classe).
    public static string ConstruirJson(List<Missatge> missatges)
    {
        EntradaXat dades = new EntradaXat();
        dades.missatges = missatges;
        return JsonUtility.ToJson(dades);
    }

    // Prefixa el desti seleccionat (i la prediccio) perque la resposta parli d'aquell vol.
    public static string AfegirContext(string pregunta, string desti, string prediccio)
    {
        if (string.IsNullOrEmpty(desti)) return pregunta;
        string ctx = "[Context: desti seleccionat " + desti;
        if (!string.IsNullOrWhiteSpace(prediccio)) ctx += "; prediccio: " + prediccio.Trim();
        return ctx + "]\n" + pregunta;
    }

    // Aquest metode es el que s'assigna al OnClick() del boto.
    public void EnviarPregunta()
    {
        if (esperant) return;

        string pregunta = campPregunta.text;
        // Si el text esta buit o nomes te espais no enviem res.
        if (string.IsNullOrWhiteSpace(pregunta))
        {
            avis = "Escriu una pregunta abans d'enviar-la.";
            MostrarConversa();
            return;
        }

        avis = "";
        esperant = true;
        botoEnviar.interactable = false;   // per no acumular peticions
        campPregunta.text = "";
        pregunta = pregunta.Trim();

        conversa.Add("<b>Tu:</b> " + pregunta);
        MostrarConversa();

        // El context nomes s'afegeix al primer missatge de la conversa
        if (historial.Count == 0)
        {
            string prediccio = textoResultado != null ? textoResultado.text : "";
            pregunta = AfegirContext(pregunta, PlayerPrefs.GetString("ultimo_destino", ""), prediccio);
        }
        StartCoroutine(ConsultarXat(pregunta));
    }

    public void NovaConversa()
    {
        if (esperant) return;
        historial.Clear();
        conversa.Clear();
        avis = "";
        MostrarConversa();
    }

    private IEnumerator ConsultarXat(string pregunta)
    {
        // Lista nova = historial + pregunta (l'historial guardat encara no es toca)
        Missatge missatgeUsuari = new Missatge();
        missatgeUsuari.role = "user";
        missatgeUsuari.content = pregunta;
        List<Missatge> enviar = new List<Missatge>(historial);
        enviar.Add(missatgeUsuari);

        byte[] cosPeticio = Encoding.UTF8.GetBytes(ConstruirJson(enviar));
        float inici = Time.realtimeSinceStartup;

        using (UnityWebRequest peticio = new UnityWebRequest(BaseUrl() + "/xat", "POST"))
        {
            peticio.uploadHandler = new UploadHandlerRaw(cosPeticio);
            peticio.downloadHandler = new DownloadHandlerBuffer();
            peticio.SetRequestHeader("Content-Type", "application/json");
            // 150 segons: el model s'executa en CPU.
            peticio.timeout = 150;
            yield return peticio.SendWebRequest();

            float durada = Time.realtimeSinceStartup - inici;

            if (peticio.result != UnityWebRequest.Result.Success)
            {
                long codiHttp = peticio.responseCode;
                string cosResposta = peticio.downloadHandler.text;
                Debug.LogError("No s'ha pogut consultar el xat."
                    + "\nCodi HTTP: " + codiHttp
                    + "\nError: " + peticio.error
                    + "\nResposta: " + cosResposta);

                esperant = false;
                botoEnviar.interactable = true;

                // Unity notifica el temps d'espera com un error de connexio.
                if (peticio.error.ToLower().Contains("timeout"))
                    avis = "S'ha superat el temps d'espera de la consulta.";
                else if (peticio.result == UnityWebRequest.Result.ConnectionError || codiHttp == 0)
                    avis = "No s'ha pogut connectar amb FastAPI. Comprova que el backend estigui en funcionament.";
                else if (codiHttp == 400 || codiHttp == 502)
                {
                    ErrorAPI error = JsonUtility.FromJson<ErrorAPI>(cosResposta);
                    avis = error != null && !string.IsNullOrEmpty(error.detail)
                        ? error.detail
                        : "El backend ha retornat un error " + codiHttp + ".";
                }
                else if (codiHttp == 422)
                    avis = "La conversa enviada no te el format esperat.";   // detail es una llista
                else
                    avis = "Error " + codiHttp + ": " + peticio.error;

                MostrarConversa();
                yield break;
            }

            RespostaXat resposta = JsonUtility.FromJson<RespostaXat>(peticio.downloadHandler.text);
            if (resposta == null || string.IsNullOrEmpty(resposta.resposta))
            {
                Debug.LogError("La resposta no te el format esperat.");
                esperant = false;
                botoEnviar.interactable = true;
                avis = "La resposta no te el format esperat.";
                MostrarConversa();
                yield break;
            }

            historial.Add(missatgeUsuari);
            Missatge missatgeIA = new Missatge();
            missatgeIA.role = "assistant";
            missatgeIA.content = resposta.resposta;
            historial.Add(missatgeIA);

            conversa.Add("<b>IA:</b> " + resposta.resposta);
            // Sempre amb punt decimal, no amb coma.
            conversa.Add("<i>Temps de resposta: " + durada.ToString("F2", CultureInfo.InvariantCulture) + " s</i>");

            esperant = false;
            botoEnviar.interactable = true;
            MostrarConversa();
        }
    }

    private IEnumerator ConsultarEstat()
    {
        using (UnityWebRequest peticio = UnityWebRequest.Get(BaseUrl() + "/estat"))
        {
            peticio.timeout = 10;
            yield return peticio.SendWebRequest();
            if (peticio.result == UnityWebRequest.Result.Success)
                estatServidor = "Servidor connectat.";
            else
                estatServidor = "No s'ha pogut connectar amb el servidor: " + peticio.error;
            MostrarConversa();
        }
    }

    private void MostrarConversa()
    {
        if (textConversa == null) return;
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < conversa.Count; i++) text.AppendLine(conversa[i]);
        if (conversa.Count == 0 && !string.IsNullOrEmpty(estatServidor))
            text.AppendLine("<i>" + estatServidor + "</i>");
        if (esperant) text.AppendLine("<i>Esperant resposta del model...</i>");
        if (!string.IsNullOrEmpty(avis)) text.AppendLine("<b>" + avis + "</b>");
        textConversa.text = text.ToString();
    }
}
