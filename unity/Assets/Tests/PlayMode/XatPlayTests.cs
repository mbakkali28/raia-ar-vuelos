using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Text;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Proves del client de xat (ClientXatApi) que no necessiten Ollama.
public class XatPlayTests
{
    static TMP_Text Conversa() { return GameObject.Find("TextoConversa").GetComponent<TMP_Text>(); }

    static IEnumerator Esperar(System.Func<bool> cond, float segons = 20f)
    {
        float t = 0;
        while (!cond() && t < segons) { t += Time.unscaledDeltaTime; yield return null; }
        Assert.IsTrue(cond(), "Temps d'espera esgotat");
    }

    IEnumerator CarregarEscena(string urlApi)
    {
        PlayerPrefs.DeleteKey("ultimo_destino");
        PlayerPrefs.SetString("api_url", urlApi);
        yield return SceneManager.LoadSceneAsync("Vuelos", LoadSceneMode.Single);
        yield return null;
    }

    // L'asmdef de proves no veu Assembly-CSharp: accedim al client per reflexio.
    static System.Type TipusXat() { return System.Type.GetType("ClientXatApi, Assembly-CSharp", true); }

    static object NouMissatge(string role, string content)
    {
        System.Type t = System.Type.GetType("Missatge, Assembly-CSharp", true);
        object m = System.Activator.CreateInstance(t);
        t.GetField("role").SetValue(m, role);
        t.GetField("content").SetValue(m, content);
        return m;
    }

    [Test]
    public void ConstruirJson_SegueixElContracteDeXat()
    {
        System.Type missatge = System.Type.GetType("Missatge, Assembly-CSharp", true);
        System.Collections.IList historial = (System.Collections.IList)System.Activator.CreateInstance(
            typeof(List<>).MakeGenericType(missatge));
        historial.Add(NouMissatge("user", "Hola"));
        historial.Add(NouMissatge("assistant", "Bon dia"));
        historial.Add(NouMissatge("user", "Quin preu?"));
        string json = (string)TipusXat().GetMethod("ConstruirJson").Invoke(null, new object[] { historial });
        Assert.AreEqual(
            "{\"missatges\":[{\"role\":\"user\",\"content\":\"Hola\"},"
            + "{\"role\":\"assistant\",\"content\":\"Bon dia\"},"
            + "{\"role\":\"user\",\"content\":\"Quin preu?\"}]}", json);
    }

    [Test]
    public void AfegirContext_NomesPrefixaSiHiHaDesti()
    {
        var m = TipusXat().GetMethod("AfegirContext");
        Assert.AreEqual("Hola", (string)m.Invoke(null, new object[] { "Hola", "", "" }));
        string amb = (string)m.Invoke(null, new object[] { "Hola", "JFK", "TURISTA P(premium) = 10.0 %" });
        StringAssert.Contains("JFK", amb);
        StringAssert.Contains("TURISTA", amb);
        StringAssert.EndsWith("Hola", amb);
    }

    static void Pregunta(Component client, string text)
    {
        ((TMP_InputField)TipusXat().GetField("campPregunta").GetValue(client)).text = text;
        TipusXat().GetMethod("EnviarPregunta").Invoke(client, null);
    }

    [UnityTest]
    public IEnumerator SenseApi_MostraMissatgeDError_SenseExcepcio()
    {
        LogAssert.ignoreFailingMessages = true;   // el Debug.LogError d'error de xarxa es esperat
        yield return CarregarEscena("http://127.0.0.1:9");   // port sense API
        GameObject xat = GameObject.Find("Gestor");
        Component client = xat.GetComponent(TipusXat());
        Assert.IsNotNull(client, "l'escena ha de tenir el panell de xat");
        Pregunta(client, "Hola");
        yield return Esperar(() => Conversa().text.Contains("No s'ha pogut connectar"));
        Assert.IsTrue(((UnityEngine.UI.Button)TipusXat().GetField("botoEnviar").GetValue(client)).interactable, "el boto s'ha de reactivar");
        PlayerPrefs.DeleteKey("api_url");
    }

    [UnityTest]
    public IEnumerator AmbServidorFals_EnviaElContracteIMostraLaResposta()
    {
        string cos = null;
        var llistener = new HttpListener();
        int port = 18931;
        llistener.Prefixes.Add("http://127.0.0.1:" + port + "/");
        llistener.Start();
        try
        {
            var ctxTask = llistener.GetContextAsync();
            yield return CarregarEscena("http://127.0.0.1:" + port);
            GameObject xat = GameObject.Find("Gestor");
        Component client = xat.GetComponent(TipusXat());
            // Atencio: /estat tambe arriba al servidor fals; el servim i seguim fins al POST /xat
            Pregunta(client, "Hola");
            float t = 0;
            while (t < 20f && cos == null)
            {
                if (ctxTask.IsCompleted)
                {
                    var ctx = ctxTask.Result;
                    ctxTask = llistener.GetContextAsync();
                    string resp = "[]";   // /destinos de VuelosApi espera una llista
                    if (ctx.Request.HttpMethod == "POST" && ctx.Request.Url.AbsolutePath == "/xat")
                    {
                        using (var r = new System.IO.StreamReader(ctx.Request.InputStream, Encoding.UTF8))
                            cos = r.ReadToEnd();
                        resp = "{\"resposta\":\"Resposta de prova\"}";
                    }
                    byte[] b = Encoding.UTF8.GetBytes(resp);
                    ctx.Response.ContentType = "application/json";
                    ctx.Response.OutputStream.Write(b, 0, b.Length);
                    ctx.Response.Close();
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual("{\"missatges\":[{\"role\":\"user\",\"content\":\"Hola\"}]}", cos);
            yield return Esperar(() => Conversa().text.Contains("Resposta de prova"));
        }
        finally { llistener.Stop(); }
        PlayerPrefs.DeleteKey("api_url");
    }
}
