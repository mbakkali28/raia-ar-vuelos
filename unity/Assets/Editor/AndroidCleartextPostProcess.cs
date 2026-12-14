#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

// Assegura android:usesCleartextTraffic="true" al AndroidManifest.xml generat per Gradle
// perque Android 9+ permeti connexions http:// a l'API local / Tailscale.
public class AndroidCleartextPostProcess : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 100;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
        if (!File.Exists(manifestPath))
        {
            Debug.LogWarning("AndroidCleartextPostProcess: no trobat " + manifestPath);
            return;
        }

        var doc = new XmlDocument();
        doc.Load(manifestPath);

        XmlNode appNode = doc.SelectSingleNode("/manifest/application");
        if (appNode == null) return;

        const string androidNs = "http://schemas.android.com/apk/res/android";
        XmlAttribute attr = doc.CreateAttribute("android", "usesCleartextTraffic", androidNs);
        attr.Value = "true";
        appNode.Attributes.SetNamedItem(attr);

        doc.Save(manifestPath);
        Debug.Log("AndroidCleartextPostProcess: usesCleartextTraffic=true aplicat a " + manifestPath);
    }
}
#endif
