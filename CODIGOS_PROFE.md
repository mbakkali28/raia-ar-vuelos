# Códigos de clase que reutilizamos

Todo esto sale de los materiales de la asignatura (PDFs, `GetRequest.cs`, `PostRequest.cs`, `FastApiDemo.cs` y `MapaMetro.unitypackage`). Va copiado tal cual, para tenerlo a mano al montar el proyecto.

## 1. PlayerPrefs

Guarda `int`, `float` y `string` entre sesiones. No es seguro para datos sensibles.

```csharp
PlayerPrefs.SetString("NomJugador", "Joan");
string nom = PlayerPrefs.GetString("NomJugador", "valor per defecte");
PlayerPrefs.DeleteKey("NomJugador");
PlayerPrefs.Save(); // normalment no cal
```

En el proyecto lo usamos para `api_url` y `ultimo_destino`.

## 2. OnMouseDown

Se llama al hacer clic sobre un GameObject que tiene **Collider** (no en la capa Ignore Raycast, script en el mismo GameObject, en modo Play).

```csharp
private void OnMouseDown()
{
    Debug.Log("Has fet clic sobre aquest objecte!");
}
```

## 3. GET con Newtonsoft (`GetRequest.cs` de clase)

Hace falta importar `JsonNet.9.0.1.unitypackage` (Assets > Import Package > Custom Package).

```csharp
using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using Newtonsoft.Json.Linq;

public class GetRequest : MonoBehaviour
{


    IEnumerator Start()
    {
        float lat = 41.275f;
        float lon = 1.985f;

        string url = $"https://api.bigdatacloud.net/data/reverse-geocode-client?latitude={lat}&longitude={lon}&localityLanguage=en";

        Debug.Log("URL:" + url);

        UnityWebRequest req = UnityWebRequest.Get(url);

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("Error: " + req.error);
            yield break;
        }

        string json = req.downloadHandler.text;

        JObject obj = JObject.Parse(json);

        string locality = (string)obj["locality"];
       
        Debug.Log("City/locality: " + locality);
     
    }
}
```

## 4. POST con JSON (`PostRequest.cs` de clase)

`UploadHandlerRaw` envía el cuerpo tal cual y `Content-Type: application/json` avisa al servidor de que es JSON.

```csharp
using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using Newtonsoft.Json.Linq;
using System.Text;

public class PostRequest : MonoBehaviour
{


    void Start()
    {
        StartCoroutine(SendPOST());
    }

    IEnumerator SendPOST()
    {
        // 1. Crear un objecte JSON amb Newtonsoft
        JObject jsonToSend = new JObject();
        jsonToSend["latitude"] = 41.275;
        jsonToSend["longitude"] = 1.985;
        jsonToSend["message"] = "Hello from Unity + Newtonsoft!";

        string jsonString = jsonToSend.ToString();
        byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonString);

        // 2. Crear la petició POST
        UnityWebRequest req = new UnityWebRequest("https://postman-echo.com/post", "POST");
        req.uploadHandler = new UploadHandlerRaw(bodyRaw);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");

        // 3. Enviar la petició
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("POST Error: " + req.error);
            yield break;
        }

        // 4. Llegir la resposta
        string response = req.downloadHandler.text;
        Debug.Log("Raw response: " + response);

        // 5. Parsejar la resposta amb Newtonsoft
        JObject obj = JObject.Parse(response);

        // El servidor retorna el JSON enviat dins de "json"
        float returnedLat = (float)obj["json"]["latitude"];
        float returnedLon = (float)obj["json"]["longitude"];
        string returnedMsg = (string)obj["json"]["message"];

        Debug.Log("Returned latitude: " + returnedLat);
        Debug.Log("Returned longitude: " + returnedLon);
        Debug.Log("Returned message: " + returnedMsg);
    }
}
```

Diferencia con `WWWForm`: el formulario solo sirve para texto simple (`application/x-www-form-urlencoded`) y no admite JSON anidado. Para APIs modernas (FastAPI) se usa JSON.

## 5. Unity ↔ FastAPI (`FastApiDemo.cs` de clase)

Esta versión usa `JsonUtility`. Ojo con dos cosas, como ya vimos en la entrega anterior: el `using static UnityEditor.PlayerSettings;` rompe el build, y `timeout = 10` es poco si la API tarda. En el proyecto usamos Newtonsoft, como en las secciones 3 y 4.

```csharp
using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using static UnityEditor.PlayerSettings;

[System.Serializable]
public class MissatgeUsuari
{
    public string missatge;
}
// Estructura de les dades que retorna FastAPI. 
[System.Serializable]
public class RespostaServerFastAPI
{
    public string missatge;
} 



public class FastApiDemo : MonoBehaviour
{
    public TMP_Text respostaServer;

    private const string UrlApi = "http://127.0.0.1:8000/salutacioPersonalitzada";
    private void Start()
    {
        StartCoroutine(ConsultarEstat());
        StartCoroutine(EnviarMissatge("Lola"));
    }
    private IEnumerator ConsultarEstat()
    {
        using (UnityWebRequest peticio =
        UnityWebRequest.Get("http://127.0.0.1:8000/salutacio"))
        {
            // Enviem la petició i esperem que acabi. 
            yield return peticio.SendWebRequest();

            if (peticio.result == UnityWebRequest.Result.Success)
            {
                Debug.Log(peticio.downloadHandler.text);
                respostaServer.GetComponent<TMP_Text>().text = peticio.downloadHandler.text;
            }
            else { 
                Debug.LogError(peticio.error);
                respostaServer.GetComponent<TMP_Text>().text = peticio.error;
            }
            
        }
    
    }
    private IEnumerator EnviarMissatge(string missatge)
    {
            //  Preparem les dades que enviarem. 
            MissatgeUsuari dades = new MissatgeUsuari();
            dades.missatge = missatge;
            //  Convertim l'objecte C# a JSON i després a bytes. 
            string json = JsonUtility.ToJson(dades);
            byte[] cosPeticio = Encoding.UTF8.GetBytes(json);

            using (UnityWebRequest peticio = new UnityWebRequest(UrlApi, "POST"))
            {
                //   Configurem el cos de la petició i la recepció.
                peticio.uploadHandler = new UploadHandlerRaw(cosPeticio);
                peticio.downloadHandler = new DownloadHandlerBuffer();
                // El backend ha de saber que enviem JSON. 
                peticio.SetRequestHeader(
                "Content-Type",
                "application/json"
                );
                peticio.timeout = 10;
                //   Enviem la petició i esperem que finalitzi.
                yield return peticio.SendWebRequest();
                if (peticio.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError(
                    "No s'ha pogut consultar la decisió."
                    + "\nCodi HTTP: " + peticio.responseCode
                    + "\nError: " + peticio.error
                    + "\nResposta: " + peticio.downloadHandler.text
                    );
                    yield break;
                }
            //  Convertim el JSON rebut en un objecte C#. 
                RespostaServerFastAPI decisio =
                JsonUtility.FromJson<RespostaServerFastAPI>(peticio.downloadHandler.text);
                // Comprovem que hi hagi els camps que esperem. 
                if (decisio == null || string.IsNullOrEmpty(decisio.missatge))
                {
                    Debug.LogError("La resposta no té el format esperat.");
                    yield break;
                }
                // Accedim directament als camps de la resposta.
                Debug.Log("Missatge: " + decisio.missatge);
            }
    }
}
```

## 6. GPS (`Input.location`)

```csharp
IEnumerator Start()
{
    if (!Input.location.isEnabledByUser) { Debug.Log("El GPS no està activat per l'usuari."); yield break; }
    Input.location.Start();
    int maxWait = 20;
    while (Input.location.status == LocationServiceStatus.Initializing && maxWait > 0)
    { yield return new WaitForSeconds(1); maxWait--; }
    if (maxWait < 1 || Input.location.status == LocationServiceStatus.Failed)
    { Debug.Log("No s'ha pogut obtenir la localització."); yield break; }
    Debug.Log("Latitud: " + Input.location.lastData.latitude);
    Debug.Log("Longitud: " + Input.location.lastData.longitude);
    Input.location.Stop();
}
```

En Android/iOS hay que dar permisos de localización en Player Settings.

## 7. Tiles de OpenStreetMap (Slippy Map)

```csharp
int lon2tile(double lon, int zoom) {
    return (int)Math.Floor((lon + 180.0) / 360.0 * (1 << zoom));
}
int lat2tile(double lat, int zoom) {
    return (int)Math.Floor((1.0 - Math.Log(Math.Tan(lat * Math.PI / 180.0) +
        1.0 / Math.Cos(lat * Math.PI / 180.0)) / Math.PI) / 2.0 * (1 << zoom));
}
// URL: https://tile.openstreetmap.org/{zoom}/{x}/{y}.png
```

Descarga con `UnityWebRequestTexture.GetTexture(url)` y `DownloadHandlerTexture.GetContent(request)`. Atribución obligatoria: © OpenStreetMap contributors.

## 8. MapaMetro.unitypackage

Contenido: mapa OSM de Barcelona (zoom 16, tiles guardados en `Resources2/TilesMAp`), paradas de metro desde `TRANSPORTS.json`, ubicación del usuario y distancia a un POI.

Pasos obligatorios de clase:

1. **Renombrar la carpeta `Resources2` a `Resources`** (`Resources.Load` solo lee de `Resources`).
2. **Añadir un Quad a la escena**, llamarlo `User` y asignarle `UserS.cs` y la textura del usuario (no viene por defecto en la escena).

Scripts del paquete (`Scripts2/SceneMap`):

- `MapHandlerS.cs`: carga los tiles de `Resources` con `Resources.Load<Texture2D>("TilesMAp/<fila>/<x>-<y>")` y los instancia con el prefab `TileMap`, en la posición `(i, k, 0)`. Variables estáticas `centerTileX`, `centerTileY` y `zoom`.
- `OpenDataScript.cs`: lee `TRANSPORTS.json` con `JObject.Parse("{\"list\":" + texto + "}")`, e instancia un prefab `StopMetro` por punto con `latObject`, `lonObject` y `textDescription`, y llama a `MapLocation`.
- `StopMetroScript.cs`: `MapLocation()` coloca el punto en el mapa. `OnMouseDown()` selecciona el punto, muestra el nombre y la distancia al usuario y centra la cámara. Incluye `CalcDistance` (Haversine).
- `UserS.cs`: cada 3 s lee `Input.location` (o usa una posición fija si no hay GPS) y coloca el quad.
- `CameraController.cs`: mueve y centra la cámara.

`MapLocation()` del paquete (lineal dentro del tile central, vale para zoom 16):

```csharp
public void MapLocation()
{
    int x = MapHandlerS.centerTileX;
    int y = MapHandlerS.centerTileY;
    int zoom = MapHandlerS.zoom;
    double a = DrawCubeX((double)lonObject, TileToWorldPos(x, y, zoom).X, TileToWorldPos(x + 1, y, zoom).X);
    double b = DrawCubeY((double)latObject, TileToWorldPos(x, y + 1, zoom).Y, TileToWorldPos(x, y, zoom).Y);
    this.transform.localPosition = new Vector3((float)a - 0.5f, (float)b - 0.5f, -0.1f);
}
```

## 9. OpenRouteService + RoutePointScript

Idea de clase: pedir una ruta por GET, leer `features[0].geometry.coordinates` (lista de `[lon, lat]`), y por cada par instanciar un prefab `RoutePointScript` (esfera pequeña) con su lat/lon y llamar a `MapLocation`.

```csharp
UnityWebRequest www = UnityWebRequest.Get("https://api.openrouteservice.org/v2/directions/driving-car?api_key=TU_API_KEY&start=2.122279,41.384616&end=2.187563,41.402305");
yield return www.SendWebRequest();

if (www.result != UnityWebRequest.Result.Success) { Debug.Log(www.error); }
else
{
    JObject root = JObject.Parse(www.downloadHandler.text);
    JArray features = (JArray)root["features"];
    if (features != null && features.Count > 0)
    {
        JObject geometry = (JObject)features[0]["geometry"];
        JArray coordinates = (JArray)geometry["coordinates"];
        foreach (JArray pair in coordinates)
        {
            double lon = pair[0].Value<double>();
            double lat = pair[1].Value<double>();
            GameObject route = Instantiate(routePointPrefab);
            route.GetComponent<RoutePointScript>().latObject = (float)lat;
            route.GetComponent<RoutePointScript>().lonObject = (float)lon;
            route.SendMessage("MapLocation");
        }
    }
}
```

(En clase aparece `www.isNetworkError || www.isHttpError`, que ya no existe en Unity 6: se usa `www.result != UnityWebRequest.Result.Success`. La clave de API se pide gratis en openrouteservice.org y no se sube a ningún repositorio.)

Prefab: una esfera escalada al tamaño del mapa con `RoutePointScript` (campos `latObject`, `lonObject`, `MapLocation()`, `Show()`, `Hide()`).

## 10. RA con Vuforia (First AR App) y UI

Resumen de los PDFs `FirstARAppStepsToFollowDetailed` y `UserInterface`:

1. Proyecto nuevo con la plantilla **Universal 3D** (Unity 6000.x).
2. Descargar el SDK de Vuforia para Unity desde el portal de Vuforia con **tu propia cuenta** (la licencia que da el profesor está en el PDF; no la copiamos aquí). Importar el `.unitypackage`.
3. Quitar la `Main Camera` y añadir `GameObject > Vuforia Engine > ARCamera` y `ImageTarget`.
4. Poner el objeto 3D como **hijo del ImageTarget**, en posición (0,0,0) y con escala pequeña.
5. En el ARCamera: *Open Vuforia Engine configuration* > pegar la **licencia**.
6. En Play, la webcam se abre y se enseña la imagen del target.
7. Ojo con el plano: el ImageTarget está en el plano **XZ** y la UI y el mapa del paquete están en el plano **XY**.

UI: `Canvas` (Screen Space - Overlay) con `EventSystem`; texto con `UI > Text - TextMeshPro` (importar solo *TMP Essentials*, **no** Examples and Extras); botón con `UI > Button - TextMeshPro` y `OnClick()` apuntando a un método público de un script en un GameObject.
