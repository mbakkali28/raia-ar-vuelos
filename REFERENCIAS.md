# Referencias: qué no viene del material de la profe

**Aviso importante:** no he copiado código de ningún repositorio. Todo el código nuevo lo he escrito yo en esta sesión. Cuando una parte se apoya en una fórmula o documentación pública, la cito aquí. Las URLs las he comprobado con una petición (todas responden 200), pero **no he leído su contenido en detalle**: úsalas como punto de partida y revísalas si las citáis en el informe.

## Código que no es de clase

| Qué | Dónde está | De dónde sale |
|---|---|---|
| Trayectoria como arco de círculo máximo (interpolación esférica entre dos puntos) | `api/api.py`, función `gran_circulo` | Fórmula estándar de interpolación esférica ("slerp"). Referencias: https://en.wikipedia.org/wiki/Slerp y "Intermediate points on a great circle" en https://www.movable-type.co.uk/scripts/latlong.html y https://www.edwilliams.org/avform147.htm. La he implementado yo a partir de la fórmula |
| Latitud continua de Mercator sin `Floor` (mapa mundi) | `unity/Scripts/GeoUtil.cs` | Son las mismas fórmulas de Slippy Map que dio la profe (sin el `Math.Floor`). Referencia: https://wiki.openstreetmap.org/wiki/Slippy_map_tilenames |
| Los 64 tiles de zoom 3 | `unity/Resources/TilesMundo/3/` | Descargados de `tile.openstreetmap.org`. Política de uso y atribución: https://operations.osmfoundation.org/policies/tiles/ (hay que mostrar "© OpenStreetMap contributors") |
| Endpoints con modelo de datos (`BaseModel`, `HTTPException`) | `api/api.py` | Documentación de FastAPI: https://fastapi.tiangolo.com/tutorial/body/ |
| `st.map` | `api/panel_vuelos.py` | https://docs.streamlit.io/develop/api-reference/charts/st.map |
| `FindFirstObjectByType` | `unity/Scripts/DestinoScript.cs` | Unity 6: https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Object.FindFirstObjectByType.html |
| Script de editor `CrearEscenaVuelos.cs`: `TMP_DefaultControls`, `DefaultControls`, `UnityEventTools.AddPersistentListener`, `PrefabUtility.SaveAsPrefabAsset`, `PlayerSettings.insecureHttpOption` | `unity/Editor/CrearEscenaVuelos.cs` | Documentación de Unity (Scripting API) y del paquete uGUI/TMP: https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ (buscar cada clase). Escrito por mí a partir de la documentación |
| Vuforia Engine 11.4.4 (`com.ptc.vuforia.engine`, ARCamera, ImageTarget) | `unity-proyecto/Packages/com.ptc.vuforia.engine-11.4.4.tgz`, `Assets/Editor/CrearEscenaVuelos.cs` | **Del material de la profe**: paquete `add-vuforia-package-11-4-4.unitypackage` y PDF `FirstARAppStepsToFollowDetailed.pdf`. El script de editor que automatiza esos pasos lo escribí yo |
| `RAIA_target.png` (imagen del Image Target) | `unity-proyecto/Assets/Targets/`, `RAIA_target.png` | Generada por mí con Pillow (formas aleatorias y texto); no viene de ninguna fuente externa. Sustituye al `LogoUPC` del PDF, que no está en el equipo |
| Tests de PlayMode (`[UnityTest]`, `SceneManager.LoadSceneAsync`) | `unity-proyecto/Assets/Tests/PlayMode/` | Unity Test Framework: https://docs.unity3d.com/Packages/com.unity.test-framework@1.4/manual/index.html |
| `faltan_destinos.py` | `api/faltan_destinos.py` | Escrito por mí; misma limpieza del CSV que `api.py` |
| "Allow downloads over HTTP" (Android) | `GUIA_PASO_A_PASO.md` | Ajustes de Player de Unity: https://docs.unity3d.com/6000.0/Documentation/Manual/class-PlayerSettingsAndroid.html |

## Lo que viene de Estrategia 1 (vuestro Drive, no de la profe)

La carga y limpieza de `MAD17.csv`, las 8 variables, el Random Forest (`n_estimators=100`, `criterion='entropy'`, `max_depth=10`) y el umbral de Youden de `api/api.py` están copiados de `codigo_estrategia1_streamlit.txt`. Sobre el índice de Youden: https://en.wikipedia.org/wiki/Youden%27s_J_statistic.

## Coordenadas de `api/destinos.csv` (contrastadas)

Las escribí de memoria y después las he contrastado con **GeoNames, fichero `cities15000`** (ciudades de más de 15.000 habitantes, licencia CC BY 4.0): https://download.geonames.org/export/dump/ y https://www.geonames.org/. Para cada código IATA de ciudad he buscado esa ciudad por nombre y país en GeoNames y he calculado la distancia entre las dos coordenadas (Haversine).

**Ampliación con el MAD17 real:** se añadieron 149 destinos más (ver `DESTINOS_ANADIDOS.md`), con la misma fuente (GeoNames `cities15000`, buscando por nombre y país). Aquí no hay contraste independiente porque la coordenada sale del propio GeoNames.

Resultado de la primera tanda: **las 79 ciudades coinciden, con una diferencia máxima de 14,7 km (Dubái) y la mayoría por debajo de 5 km.** No ha hecho falta corregir ninguna. A zoom 3 una unidad del mapa son unos 5.000 km, así que esa diferencia no se nota. Las diferencias vienen de que cada fuente toma un "centro" distinto de la ciudad.

Matices: los códigos IATA de ciudad como `LON`, `NYC` o `TYO` agrupan varios aeropuertos, y aquí se usa el centro de la ciudad. También he comprobado el país para no confundir ciudades con el mismo nombre (por ejemplo Santiago de Chile y Santiago de Compostela). No he usado OurAirports, porque sus datos son por aeropuerto y no por ciudad. Si citáis las coordenadas en un informe, la fuente es GeoNames (CC BY 4.0).

## Alternativas que he descartado (solo mencionadas)

- Cesium for Unity: https://cesium.com/platform/cesium-for-unity/
- Google Photorealistic 3D Tiles: https://developers.google.com/maps/documentation/tile/3d-tiles
- OpenSky Network (vuelos en directo): https://openskynetwork.github.io/opensky-api/rest.html
