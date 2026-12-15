using NUnit.Framework;

// Proves de la URL de l'API que s'escriu al mobil (no necessiten l'API).
// Com XatPlayTests: s'accedeix a Assembly-CSharp per reflexio.
public class ConnexioTests
{
    static string Normalitzar(string url)
    {
        System.Type t = System.Type.GetType("VuelosApi, Assembly-CSharp", true);
        return (string)t.GetMethod("NormalitzarUrl").Invoke(null, new object[] { url });
    }

    [Test]
    public void SenseEsquema_AfegeixHttp()
    {
        // Al navegador del mobil "100.64.1.2:8001" funciona perque el navegador hi posa http://
        Assert.AreEqual("http://100.64.1.2:8001", Normalitzar("100.64.1.2:8001"));
    }

    [Test]
    public void EspaisIBarraFinal_EsTreuen()
    {
        Assert.AreEqual("http://192.168.1.50:8001", Normalitzar("  http://192.168.1.50:8001/  "));
        Assert.AreEqual("http://portatil:8001", Normalitzar(" portatil:8001/ "));
    }

    [Test]
    public void EsquemaExistent_EsRespecta()
    {
        Assert.AreEqual("https://portatil.tail1234.ts.net", Normalitzar("https://portatil.tail1234.ts.net/"));
        Assert.AreEqual("HTTP://Host:8001", Normalitzar("HTTP://Host:8001"));
    }

    [Test]
    public void TextBuit_RetornaBuit()
    {
        Assert.AreEqual("", Normalitzar(""));
        Assert.AreEqual("", Normalitzar("   "));
        Assert.AreEqual("", Normalitzar(null));
        Assert.AreEqual("", Normalitzar("\u200B\uFEFF"));
    }

    [Test]
    public void TeclatMobil_EspaisInternsInvisiblesComesIRuta_EsNetegen()
    {
        Assert.AreEqual("http://100.74.123.80:8001", Normalitzar("100. 74. 123. 80:8001"));
        Assert.AreEqual("http://100.74.123.80:8001", Normalitzar("100.74.123.80:8001\u200B"));
        Assert.AreEqual("http://100.74.123.80:8001", Normalitzar("100,74,123,80:8001"));
        Assert.AreEqual("http://100.74.123.80:8001", Normalitzar("http:/100.74.123.80:8001"));
        Assert.AreEqual("http://100.74.123.80:8001", Normalitzar("http://100.74.123.80:8001/estat"));
    }
}
