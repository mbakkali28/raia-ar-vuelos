# Guía paso a paso: vuelos desde Madrid en RA

Orden: primero la API (Parte A), después Unity sin RA (Parte B), y al final la RA con Vuforia (Parte C). Así, si algo falla, sabes en qué capa está.

Antes de empezar necesitas: Python 3.10 o superior, Unity 6000.x con la plantilla **Universal 3D**, el `MAD17.csv` del Drive (`Proyecto > Estrategia1_CabinClass`) y una cuenta de Vuforia.

---

## Parte A. Una API FastAPI + un panel Streamlit

Arquitectura: `[Unity App - Android] ⇄ [API REST - Python] ⇄ [Streamlit App]`. Una sola API (`api/api.py`, puerto **8001**) sirve a Unity y al panel (`streamlit/panel_vuelos.py`, puerto **8501**).

1. Estructura del repo: `api/` (`api.py`), `streamlit/` (`panel_vuelos.py`), `datasets/` (pon aquí `MAD17.csv`; `destinos.csv` ya está) y `unity/` (proyecto Unity). No hace falta `MAD17_PATH`.
2. Crea el entorno e instala (una sola vez: `api/requirements.txt` sirve para `api/` y `streamlit/`):
   ```
   uv venv -p 3.12 .venv && uv pip install -p .venv -r api/requirements.txt
   source .venv/bin/activate      (en Windows: .venv\Scripts\activate)
   ```
   Para el asistente IA instala y arranca Ollama (una vez): `ollama pull llama3.2` y `ollama serve` (puerto 11434). Sin Ollama todo lo demás funciona; solo `/xat` y la página *Asistente IA* dan error 502.
3. Arranca la API (tarda unos 20 s porque entrena al arrancar los 7 clasificadores, validación cruzada y el `RandomForestRegressor` de precios; autodetecta CSVs con `,` o `;`):
   ```
   cd api && uvicorn api:app --host 0.0.0.0 --port 8001 --reload
   ```
4. Abre `http://127.0.0.1:8001/docs`. Prueba `GET /estat` y `GET /destinos`. Si `/destinos` sale vacío, los códigos de ciudad del dataset no coinciden con `datasets/destinos.csv`: añade las líneas que falten (`iata,lat,lon`).
5. Prueba `POST /predecir` con:
   ```json
   {"destino":"NYC","aerolinea":"IB","escalas":0,"mes":7,"tarifa_base":1800,"tasas":200}
   ```
   Debe devolver `prob_premium`, `umbral` y `clase`.
6. Arranca el panel (otra terminal, con la API ya en marcha):
   ```
   cd streamlit && streamlit run panel_vuelos.py
   ```
   Se abre en `http://localhost:8501`. Páginas: *Quiénes somos*, *Estadísticas*, *Control del modelo*, *Predicción* (con selector de modo: predecir cabina desde tarifa base o estimar tarifa base/total desde cabina), *Vuelos registrados* y *Asistente IA*. En la barra lateral puedes cambiar la URL de la API (por defecto `http://127.0.0.1:8001`).
7. Comprueba la integración: registra un vuelo desde Unity (o desde *Predicción* en el panel) y mira *Vuelos registrados*: se actualiza solo cada 3 s. El historial se guarda en `registro.json` junto a `api.py`.
8. Reentrenar: en *Control del modelo* elige el tamaño de muestra (o sube un CSV) y reentrena. El modelo de Unity cambia con él, porque comparten estado.


- Dependencias: `requirements.txt` incluye `python-multipart` (los endpoints con `Form` y `UploadFile`), `matplotlib` y `seaborn`.
- **Unity:** la URL por defecto es `http://127.0.0.1:8001`, pero si ya habías guardado una URL (`PlayerPrefs`, clave `api_url`) se conserva la antigua: pulsa *Connexió* (arriba a la derecha), escribe la URL con el puerto 8001 y pulsa *Connectar*.

### Asistente IA (Ollama)

Con `ollama serve` activo y la API en marcha, abre el panel (`cd streamlit && streamlit run panel_vuelos.py`) y entra en *Asistente IA*: escribe una pregunta y verás la respuesta con su tiempo. Marca «Incluir el vuelo elegido en Predicción» (tras elegir un vuelo en esa página) para que el asistente hable de ese destino y su probabilidad. Desde la consola:
```
curl -s -X POST localhost:8001/xat -H 'content-type: application/json' -d '{"missatges":[{"role":"user","content":"¿Qué es el umbral de Youden?"}]}'
```
La primera respuesta tarda más (carga del modelo en CPU). Es el patrón de clase `xat_ollama` (`api.py` + `app.py`).

### Pruebas automáticas

```
python -m pytest api/tests
python -m pytest streamlit/tests    # necesitan la API en marcha en 8001
```

Suite Python (`api/tests` + `streamlit/tests`): **82 passed, 5 skipped**.
Tests de PlayMode de Unity headless (`ConnexioTests`, `GlobusTests`, `VuelosPlayTests` en `unity/Assets/Tests/PlayMode/`, con la API en 8001): **17/17 passed**.

---

## Parte B. Unity: mapa, puntos, trayectoria y llamadas a la API (sin RA todavía)

> **Versión actual:** la app ya no usa el mapa plano de tiles OSM ni el chat: muestra un globo 3D (textura NASA, `GlobusScript` + `GlobusControl`, con `mirarCamera = false` por defecto para evitar vibraciones en RA) y UI móvil (panel inferior arrastrable con la lista de destinos, `DropdownModo` para predecir cabina por precio o deducir precio por cabina con `DropdownCabina`, y `TextoAerolineas` con precios medios y resultados por aerolínea). Controles: **1 dedo** toca ciudades sin girar el globo; **2 dedos** giran y pellizcan para zoom (en Editor/PC: clic izquierdo toca, clic derecho arrastra para girar, rueda zoom). Al predecir, el arco se colorea en amarillo (Premium) o azul/cian (Turista). Todo lo monta el menú **RAIA > Crear escena vuelos** / **Crear escena vuelos AR**. Los pasos B1-B3 de abajo describen cómo se hizo la primera versión a mano, con lo visto en clase.

### B0. Atajo: proyecto ya montado

La carpeta `unity/` es un proyecto Unity 6 (Universal 3D) ya creado con `JsonNet`, los scripts, los tiles, TextMeshPro y la escena `Assets/Scenes/Vuelos.unity` generada por `Assets/Editor/CrearEscenaVuelos.cs`. Ábrelo con Unity Hub (6000.x; si lo tenías añadido con la ruta antigua `unity/`, quítalo y vuelve a añadirlo desde `unity/`), arranca la API y pulsa Play. Si prefieres montarlo tú, o recrear la escena en un proyecto vacío: copia `unity/Assets/Scripts`, `unity/Assets/Resources` y `unity/Assets/Editor` a `Assets/`, importa JsonNet y los TMP Essentials y ejecuta el menú **RAIA > Crear escena vuelos**. Lo que sigue (B1-B3) es lo mismo hecho a mano.

### B1. Proyecto y paquetes
1. Proyecto nuevo con **Universal 3D**.
2. `Assets > Import Package > Custom Package` y elige `JsonNet.9.0.1.unitypackage` (Newtonsoft).
3. Importa `MapaMetro.unitypackage` **solo para sacar el prefab `TileMap`**: en la ventana de importación deja marcado solo `Prefabs2/TileMap.prefab` y `Materials2`. Renombra la carpeta `Prefabs2` a `Prefabs`.
   *Alternativa sin el paquete:* crea un Quad, ponle un material con shader `Unlit/Texture` y guárdalo como prefab `TileMap`.
4. Copia a `Assets/` los 5 scripts de `unity/Assets/Scripts/` y la carpeta `unity/Assets/Resources/` (queda `Assets/Resources/TilesMundo/3/0-0.png` ... `7-7.png`). **Tiene que llamarse exactamente `Resources`**, porque `Resources.Load` solo lee de ahí.

### B2. Prefabs
1. **Destino**: `GameObject > 3D Object > Sphere`. Escala `0.12`. Déjale el Collider (lo necesita `OnMouseDown`). Añade `DestinoScript`. Material de color visible. Arrástralo a `Prefabs` y bórralo de la escena.
2. **PuntoRuta**: otra esfera, escala `0.05`. **Quítale el Collider** (si no, tapa los clics a los destinos). Añade `RoutePointScript`. Guárdalo como prefab y bórralo de la escena.

### B3. Escena (primero en el plano XY, para ver el mapa en la cámara normal)
1. `MapaRoot`: GameObject vacío en (0,0,0).
2. `Gestor`: GameObject vacío con los componentes `MapaMundoScript` y `VuelosApi`.
   - En `MapaMundoScript`: `Tile Map Prefab` = prefab `TileMap`, `Mapa Root` = `MapaRoot`.
   - En `VuelosApi`: `Mapa Root`, `Destino Prefab`, `Punto Ruta Prefab` y los elementos de UI (siguiente punto).
3. Canvas (Screen Space - Overlay) con:
   - `Text (TMP)` para `Texto Info` (arriba).
   - `Text (TMP)` para `Texto Resultado`.
   - `TMP_Dropdown` para `Dropdown Aerolinea`.
   - `TMP_InputField` para `Input Tarifa` (*Content Type = Decimal Number*).
   - `Slider` para `Slider Mes` (*Min 1, Max 12, Whole Numbers activado*).
   - 3 botones: **Predecir** (`OnClick` → `VuelosApi.Predir`), **Registrar** (→ `Registrar`) y **Ver historial** (→ `VeureHistorial`). El `OnClick` se arrastra desde el GameObject `Gestor`.
   - Un `TMP_InputField` "URL API" con `On End Edit` → `VuelosApi.CanviarUrl` (para el móvil).
   - Un texto pequeño "© OpenStreetMap contributors".
4. Cámara: `Main Camera` en (0, 0, -10), mirando al mapa. Si se ve poco, en *Projection = Orthographic* con tamaño 4.5.
5. Con la API en marcha, pulsa **Play**: debe aparecer el mapa mundi con un punto por destino. Clica un punto: se dibuja la trayectoria desde Madrid, se rellena el formulario y **Predecir** muestra Premium o Turista.

### B4. Comprobaciones
- Madrid tiene que quedar en la península ibérica y Nueva York en la costa este de EE. UU. Si todo sale desplazado, `GeoUtil.centerTileX` y `centerTileY` no valen `3` o los tiles no están donde toca.
- Si no pasa nada al clicar: ¿el prefab Destino tiene Collider? ¿Hay un `EventSystem` en la escena? ¿La cámara tiene la etiqueta `MainCamera`?

---

## Parte C. RA con Vuforia

**Atajo (ya hecho en `unity/`):** el paquete Vuforia 11.4.4 está instalado y la escena `Assets/Scenes/VuelosAR.unity` (menú **RAIA > Crear escena vuelos AR**) tiene el ARCamera, el ImageTarget con `RAIA_target.png`, y el `Globus` como hijo del target (`mirarCamera = false` por defecto para evitar vibraciones en el tracking). Te falta solo:

1. Aceptar el *Vuforia Developer Agreement* (Vuforia te lo pide al hacer Play).
2. ARCamera → *Open Vuforia Engine configuration* → *Add license* → copiar la licencia del portal (https://developer.vuforia.com/develop/licenses) y pegarla. **No la escribas en ningún fichero que se entregue.**
3. Play: se abre la cámara. Enseña `RAIA_target.png` (en pantalla o impresa) y debe aparecer el mapa encima.

**Si lo haces a mano** (pasos del PDF *First AR App*):

1. Proyecto Universal 3D. Importa el paquete de Vuforia (`add-vuforia-package-11-4-4.unitypackage`).
2. Quita (desactiva) la `Main Camera`. Añade `GameObject > Vuforia Engine > AR Camera` e `Image Target`, con el ImageTarget en (0, 0, 0). Arrastra la imagen al ImageTarget.
3. Licencia como arriba.
4. Haz `MapaRoot` **hijo del ImageTarget** con:
   - Position (0, 0, 0).
   - **Rotation X = 90**: el mapa está en el plano XY y el ImageTarget en el XZ.
   - Escala = ancho del target / 8 (con target de ancho 1, `0.125`).
5. Los tiles, destinos y puntos ya se crean como hijos de `MapaRoot`, así que se mueven con el target. En el móvil `OnMouseDown` funciona con toques.

### Móvil (Android)
- *Player Settings > Other Settings > Allow downloads over HTTP = Always allowed* (Unity bloquea `http://` por defecto y la API local no tiene HTTPS).
- El móvil y el PC en la misma wifi. Pulsa *Connexió*, escribe `IP_DEL_PC:8001` (con `ipconfig`; el `http://` se añade solo; con Tailscale, la IP `100.x.y.z`) y pulsa *Connectar*. La barra de arriba dice si ha conectado. `127.0.0.1` en el móvil sería el propio móvil. Se guarda con `PlayerPrefs`.
- Permite en el firewall del PC el puerto 8001.

---

## Problemas típicos

| Síntoma | Causa y arreglo |
|---|---|
| Mapa gris, sin tiles | La carpeta no se llama `Resources` o falta `TilesMundo/3` |
| `Newtonsoft.Json` no se encuentra | Falta importar `JsonNet.9.0.1.unitypackage` |
| `Error API: Cannot connect to destination host` | La API no está en marcha o la URL es incorrecta |
| Puntos en sitio equivocado | Se ha usado `StopMetroScript.MapLocation` en lugar de `GeoUtil` |
| Trayectoria "dentada" | Sube `?puntos=40` a 80 en `VuelosApi.DibuixarTrajectoria` |
| `/destinos` devuelve pocas ciudades | Faltan códigos en `datasets/destinos.csv` |
