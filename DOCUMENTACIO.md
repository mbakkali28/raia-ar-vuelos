# DOCUMENTACIO: qué hace cada fichero, endpoints, pruebas y referencias

Solo para entenderlo (no se entrega, salvo que se decida lo contrario). Para el contexto, ver `EXPLICACION.md`; para lanzarlo, `GUIA_PASO_A_PASO.md`.

## Qué hace cada fichero

| Fichero | Qué hace |
|---|---|
| `api/api.py` | Carga `MAD17.csv`, entrena el Random Forest (Estrategia 1) al arrancar y expone los endpoints para Unity (puerto 8001). Convierte la ciudad en lat/lon con `destinos.csv` y calcula el arco Madrid→destino (círculo máximo). Guarda los vuelos registrados en `api/registro.json` (se crea al registrar; está en `.gitignore`). |
| `api/destinos.csv` | `iata,lat,lon`: MAD + los destinos con coordenadas (295 líneas de datos). Con el MAD17 real, `/destinos` devuelve **292** destinos (97,59 % de los pasajeros); 1724 de los 2016 códigos siguen sin coordenadas. |
| `streamlit/panel_vuelos.py` | Panel Streamlit propio que consume mi API (mapa, predicción, registro). |
| `api/faltan_destinos.py` | `python faltan_destinos.py [ruta/MAD17.csv]` (por defecto `datasets/MAD17.csv`): lista los códigos del MAD17 sin coordenadas, ordenados por pasajeros. |
| `api/requirements.txt` | Se instala una sola vez y sirve para `api/` y `streamlit/`. Dependencias de mi API, mi panel y los ficheros de Xavier (incluye `python-multipart`, `matplotlib`, `seaborn`). |
| `api/estrategia1_FastAPI_cabinclass.py` | Backend de Xavier (puerto 8000). No se toca; lee `datasets/MAD17.csv`. Mi `api.py` no lo importa ni lo usa: reimplementa el mismo pipeline. |
| `streamlit/estrategia1_streamlitAPI_cabinclass.py` | Streamlit de Xavier (puerto 8501), llama a su backend. No se toca; solo hace falta para enseñar su parte (gráficos, comparación de modelos). |
| `datasets/MAD17.csv` | Dataset (224.729 filas, 2017, origen Madrid). Está en `.gitignore`. |
| `RAIA_target.png` | Imagen del Image Target para imprimir o enseñar en pantalla. |
| `unity/Assets/Scripts/GeoUtil.cs` | Slippy Map sin `Floor`: lat/lon → posición local en el mapa de 8×8 tiles. |
| `unity/Assets/Scripts/MapaMundoScript.cs` | Instancia los 64 tiles (prefab `TileMap`) con su textura de `Resources`. |
| `unity/Assets/Scripts/DestinoScript.cs` | Prefab clicable de cada ciudad. `OnMouseDown` avisa a `VuelosApi`. |
| `unity/Assets/Scripts/RoutePointScript.cs` | Prefab de cada punto de la trayectoria. |
| `unity/Assets/Scripts/VuelosApi.cs` | Cliente HTTP: carga destinos, detalle, trayectoria, predice, registra y pinta el historial. Guarda URL y último destino en `PlayerPrefs`. |
| `unity/Assets/Editor/CrearEscenaVuelos.cs` | Menús `RAIA > Crear escena vuelos` y `Crear escena vuelos AR`: crean prefabs, escena, UI, referencias y la estructura Vuforia. |
| `unity/Assets/Resources/TilesMundo/3/` | 64 tiles OSM del mundo a zoom 3. |
| `unity/` | Proyecto Unity 6 (único): scripts, tiles, escenas `Vuelos` y `VuelosAR`, Vuforia 11.4.4 y JsonNet. Hay que volver a añadirlo en Unity Hub desde esta ruta. |
| `unity/Assets/Tests/PlayMode/` | Tests de PlayMode que cargan las escenas y las prueban contra la API. |

## Endpoints

### Mi API para Unity (`api/api.py`, puerto 8001)

| Método | Ruta | Devuelve |
|---|---|---|
| GET | `/estat` | Comprobación de que el servidor está vivo (`"estat":"ok"`) |
| GET | `/destinos` | Ciudades con lat/lon, pasajeros y % premium |
| GET | `/destinos/{iata}` | Valores típicos (tarifa, tasas, aerolíneas) para precargar el formulario |
| GET | `/trayectoria/{iata}?puntos=40` | Puntos `[lon, lat]` del arco Madrid → destino (mismo formato que OpenRouteService) |
| POST | `/predecir` | Entrada `{destino, aerolinea, escalas, mes, tarifa_base, tasas, pasajeros, cuota_aerolinea}` (los tres últimos opcionales: si faltan, se usan los típicos del destino). Salida `{prob_premium, umbral, clase: "PREMIUM"\|"DISCOUNT_COACH"}` |
| POST | `/registrar` | Lo mismo que `/predecir` y lo guarda en `registro.json` |
| GET | `/historial` | Vuelos registrados |
| DELETE | `/historial` | Borra el historial |

Errores: destino inexistente o sin coordenadas → 404; aerolínea desconocida → 400.

### Backend de los compañeros (`estrategia1_FastAPI_cabinclass.py`, puerto 8000)

| Método y ruta | Entrada | Salida |
|---|---|---|
| `GET /quienes_somos` | — | `{titulo, subtitulo, que_hacemos, casos_uso:[{titulo, descripcion}], arquitectura}` |
| `GET /metadata` | — | `{cargado, filas_totales, sample_actual, regiones, aerolineas}` (`cargado:false` si no hay datos) |
| `POST /cargar_y_entrenar` | `multipart/form-data`: `sample_size` (int; `0` = completo) y `file` (CSV, opcional) | `{mensaje, filas_totales, muestra_entrenada, auc_rf, umbral_optimo, regiones, aerolineas}` |
| `POST /predecir` | JSON `{base_fare, taxes, stops, passengers, airline_share, region, airline, month}` | `{clasificacion, prediccion_binaria, probabilidad, umbral_optimo, auc_rf, explicacion}` |
| `POST /grafico` | JSON `{tipo_grafico, vuelo:{...}}` | `{imagen_b64, intro, interpretacion, (tabla), (auc_mean/auc_std/f1_mean/f1_std)}` |

`tipo_grafico` válidos: `roc_sensibilidad`, `comparativa_modelos`, `matriz_importancia`, `heatmap`, `cross_validation`. `clasificacion` es `"CABINA PREMIUM (1)"` o `"DISCOUNT COACH (0)"`. Detalles: entrena 7 modelos al arrancar (`/metadata` no responde hasta acabar), el estado vive en memoria, `region`/`airline` desconocidos se mapean a 0 sin error, sin CORS, sin coordenadas ni registro.

### Modelo común (Estrategia 1)

`Premium_Cabin = Cabin Class != 'Discount Coach'` (target). Variables, en este orden: `Avg. Base Fare(USD)`, `Taxes_USD`, `Num_Stops`, `Passengers`, `Airline Share`, `Region_Code`, `Airline_Code`, `Month` (sin `Cabin Class`, ingresos ni `PPDEW`, para evitar data leakage). Muestra estratificada de 30.000 filas, split 70/30 (`random_state=42`), `StandardScaler`, `RandomForestClassifier(n_estimators=100, criterion='entropy', max_depth=10, random_state=1)` y umbral de Youden. El `MAD17.csv` lleva cada fila entre comillas dobles y decimales con coma; ambas cargas lo limpian igual.

## Flujo de una petición (clic en NYC)

1. Clic → `DestinoScript.OnMouseDown` → `VuelosApi.SeleccionarDestino("NYC")`.
2. `GET /destinos/NYC` → JSON con aerolíneas y valores típicos → se rellenan desplegable y tarifa.
3. `GET /trayectoria/NYC?puntos=40` → `coordinates` → un `PuntoRuta` por punto, colocado con `GeoUtil`.
4. Predecir → `POST /predecir` (JSON con Newtonsoft + `UploadHandlerRaw`) → la UI muestra PREMIUM o TURISTA.
5. Registrar → `POST /registrar`; Ver historial → `GET /historial` y dibuja cada trayectoria (amarillo = premium, azul = turista).

## Pruebas realizadas

**Última sesión (MAD17 real):**
- Backend de los compañeros: `/metadata` `cargado:true`, 224.729 filas, AUC 0,911, umbral 0,3051.
- Mi API: `/destinos` → 292 destinos (97,59 % de pasajeros), todos los endpoints OK, ambos servidores a la vez.

**Pasadas anteriores (MAD17 real, 225 destinos):**
- 1800 → PREMIUM (0,925), 250 → DISCOUNT_COACH (0,143) para NYC; LON, MIA y BUE también correctos. `/trayectoria/NYC` = 5768 km, 40 puntos. `/registrar` ×2 y `/historial` OK.
- Panel Streamlit con `AppTest`: sin excepciones.
- Unity PlayMode (headless, `-runTests -testPlatform PlayMode`): clic en NEW YORK → 5768 km y 40 puntos; 1800 → PREMIUM 92,7 %; 250 → TURISTA 14,9 %; API apagada → mensaje sin excepción; `VuelosAR` carga con `MapaRoot` hijo de `ImageTarget`, sin Main Camera, 64 tiles.
- Con un CSV sintético se vio además que un destino inexistente da 404, uno sin coordenadas 404 y una aerolínea desconocida 400.

## Lo que NO está probado

- Tests de PlayMode y compilación de C# **en la última sesión** (editor abierto): no se ejecutaron.
- Render con cámara (se corrió `-nographics`), clics reales con ratón/táctil, Vuforia con cámara real (falta licencia y aceptar el Developer Agreement), build Android y móvil.
- Los últimos 67 destinos de `destinos.csv` (`BLL`..`CUC`) tienen coordenadas aproximadas, sin contrastar (ver Referencias).

---

## Referencias

**Aviso importante:** no se ha copiado código de ningún repositorio. Todo el código nuevo está escrito en esta sesión. Cuando una parte se apoya en una fórmula o documentación pública, se cita aquí. Las URLs se comprobaron con una petición (todas respondían 200), pero **no se ha leído su contenido en detalle**: úsalas como punto de partida y revísalas si las citáis en el informe.

### Código que no es de clase

| Qué | Dónde está | De dónde sale |
|---|---|---|
| Trayectoria como arco de círculo máximo (interpolación esférica) | `api/api.py`, función `gran_circulo` | Fórmula estándar ("slerp"): https://en.wikipedia.org/wiki/Slerp , "Intermediate points on a great circle" en https://www.movable-type.co.uk/scripts/latlong.html y https://www.edwilliams.org/avform147.htm. Implementada a partir de la fórmula |
| Latitud continua de Mercator sin `Floor` (mapa mundi) | `unity/Assets/Scripts/GeoUtil.cs` | Mismas fórmulas de Slippy Map de la profe sin `Math.Floor`: https://wiki.openstreetmap.org/wiki/Slippy_map_tilenames |
| Los 64 tiles de zoom 3 | `unity/Assets/Resources/TilesMundo/3/` | `tile.openstreetmap.org`. Política y atribución: https://operations.osmfoundation.org/policies/tiles/ (mostrar "© OpenStreetMap contributors") |
| Endpoints con modelo de datos (`BaseModel`, `HTTPException`) | `api/api.py` | https://fastapi.tiangolo.com/tutorial/body/ |
| `st.map` | `streamlit/panel_vuelos.py` | https://docs.streamlit.io/develop/api-reference/charts/st.map |
| `FindFirstObjectByType` | `unity/Assets/Scripts/DestinoScript.cs` | Unity 6: https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Object.FindFirstObjectByType.html |
| Script de editor `CrearEscenaVuelos.cs`: `TMP_DefaultControls`, `DefaultControls`, `UnityEventTools.AddPersistentListener`, `PrefabUtility.SaveAsPrefabAsset`, `PlayerSettings.insecureHttpOption` | `unity/Assets/Editor/CrearEscenaVuelos.cs` | Scripting API de Unity: https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ (buscar cada clase). Escrito a partir de la documentación |
| Vuforia Engine 11.4.4 (`com.ptc.vuforia.engine`, ARCamera, ImageTarget) | `unity/Packages/com.ptc.vuforia.engine-11.4.4.tgz`, `Assets/Editor/CrearEscenaVuelos.cs` | **Material de la profe**: `add-vuforia-package-11-4-4.unitypackage` y `FirstARAppStepsToFollowDetailed.pdf`. El script que automatiza esos pasos es mío |
| `RAIA_target.png` | `unity/Assets/Targets/`, raíz | Generada con Pillow (formas aleatorias y texto); sustituye al `LogoUPC` del PDF, que no está en el equipo |
| Tests de PlayMode (`[UnityTest]`, `SceneManager.LoadSceneAsync`) | `unity/Assets/Tests/PlayMode/` | https://docs.unity3d.com/Packages/com.unity.test-framework@1.4/manual/index.html |
| `faltan_destinos.py` | `api/faltan_destinos.py` | Escrito por mí; misma limpieza del CSV que `api.py` |
| "Allow downloads over HTTP" (Android) | `GUIA_PASO_A_PASO.md` | https://docs.unity3d.com/6000.0/Documentation/Manual/class-PlayerSettingsAndroid.html |

### Lo que viene de Estrategia 1 (vuestro Drive, no de la profe)

La carga y limpieza de `MAD17.csv`, las 8 variables, el Random Forest (`n_estimators=100`, `criterion='entropy'`, `max_depth=10`) y el umbral de Youden de `api/api.py` salen del código de Estrategia 1. Sobre el índice de Youden: https://en.wikipedia.org/wiki/Youden%27s_J_statistic.

### Coordenadas de `api/destinos.csv`

- **Primeras 79 ciudades:** escritas de memoria y contrastadas con **GeoNames, fichero `cities15000`** (ciudades de más de 15.000 habitantes, licencia CC BY 4.0): https://download.geonames.org/export/dump/ y https://www.geonames.org/. Coinciden todas; diferencia máxima 14,7 km (Dubái), la mayoría por debajo de 5 km. A zoom 3 una unidad del mapa son unos 5.000 km, así que no se nota.
- **149 destinos añadidos con el MAD17 real** (los siguientes por pasajeros; cobertura 63 % → 95,9 %): coordenadas de GeoNames `cities15000`, buscando la ciudad por nombre y país (p. ej. `TCI` = Santa Cruz de Tenerife, `ACE` = Arrecife, `EAP` = Basel). Aquí no hay contraste independiente porque la coordenada sale del propio GeoNames. Billund no está en `cities15000` y se omitió.
- **Últimos 67 destinos añadidos** (últimas 67 líneas de `destinos.csv`, de `BLL` a `CUC`; cobertura final 97,59 %): coordenadas **aproximadas del centro de ciudad, escritas de memoria, NO comprobadas contra GeoNames**. Si se citan en un informe, hay que contrastarlas antes.
- Los códigos IATA de ciudad como `LON`, `NYC` o `TYO` agrupan varios aeropuertos y se usa el centro de la ciudad. Se comprobó el país para no confundir ciudades homónimas (Santiago de Chile y Santiago de Compostela). No se usó OurAirports porque sus datos son por aeropuerto. La fuente a citar para los 228 primeros es GeoNames (CC BY 4.0).

### Alternativas descartadas (solo mencionadas)

- Cesium for Unity: https://cesium.com/platform/cesium-for-unity/
- Google Photorealistic 3D Tiles: https://developers.google.com/maps/documentation/tile/3d-tiles
- OpenSky Network (vuelos en directo): https://openskynetwork.github.io/opensky-api/rest.html
