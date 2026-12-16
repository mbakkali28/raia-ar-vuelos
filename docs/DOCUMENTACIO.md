# DOCUMENTACIO: qué hace cada fichero, endpoints, pruebas y referencias

Solo para entenderlo (no se entrega, salvo que se decida lo contrario). Para el contexto, ver `EXPLICACION.md`; para lanzarlo, `GUIA_PASO_A_PASO.md` (los tres viven en `docs/`).

## Qué hace cada fichero

| Fichero | Qué hace |
|---|---|
| `api/api.py` | **Única API** (puerto 8001) para Unity y para el panel. Carga `MAD17.csv` (`procesar_csv_bytes` autodetecta separador `,` o `;` y limpia espacios en columnas), entrena al arrancar los 7 clasificadores + validación cruzada + un `RandomForestRegressor` (`price_model`) para estimar `Avg. Base Fare(USD)` (~20 s) y expone los endpoints de Unity y los de Estrategia 1 fusionados, con un estado de modelo compartido (reentrenar desde el panel cambia el modelo de Unity). Convierte la ciudad en lat/lon con `datasets/destinos.csv` y calcula el arco Madrid→destino (círculo máximo). Guarda los vuelos registrados en `api/registro.json` (se crea al registrar; está en `.gitignore`). |
| `datasets/destinos.csv` | `iata,lat,lon`: MAD + los destinos con coordenadas (295 líneas de datos). Con el MAD17 real, `/destinos` devuelve **292** destinos (97,59 % de los pasajeros); 1724 de los 2016 códigos siguen sin coordenadas. |
| `streamlit/panel_vuelos.py` | **Único panel** Streamlit (puerto 8501; `cd streamlit && streamlit run panel_vuelos.py`). Solo habla con la API. Páginas: Quiénes somos (sin `subtitulo`), Estadísticas, Control del modelo, Predicción (dos modos: predecir cabina desde tarifa base o estimar tarifa base/total desde cabina), Vuelos registrados (auto-refresco 3 s, incluye los vuelos de Unity) y Asistente IA. |
| `api/faltan_destinos.py` | `python faltan_destinos.py [ruta/MAD17.csv]` (por defecto `datasets/MAD17.csv`): lista los códigos del MAD17 sin coordenadas, ordenados por pasajeros. |
| `api/geo_ollama.py` | `python geo_ollama.py [--max 50] [--dry-run] [ruta/MAD17.csv]`: para los códigos sin coordenadas (los de más pasajeros primero) pregunta a Ollama (mismo cliente OpenAI→Ollama, `llama3.2`, que `/xat`) la lat/lon en JSON estricto, la valida y la guarda en `datasets/destinos_ollama.csv` (`iata,lat,lon,fuente=ollama`). Es idempotente (no repite los ya guardados) y a mano, no al arrancar la API. Se rechaza lo no numérico, fuera de rango, (0,0) y lo que queda a más de 4000 km del centroide de los destinos con coordenadas de su `Destination Region Name`; los rechazados solo se listan por pantalla. |
| `datasets/destinos_ollama.csv` | Coordenadas generadas por Ollama. `api.py` lo lee después de `destinos.csv` y **nunca** pisa un código de `destinos.csv`. **Son aproximadas y no verificadas** (un modelo de 3B falla a menudo en ciudades poco conocidas: en la primera tanda de 30, 13 salieron mal a ojo y se borraron a mano). |
| `api/requirements.txt` | Se instala una sola vez y sirve para `api/` y `streamlit/`. Dependencias de la API y del panel (incluye `python-multipart`, `matplotlib`, `seaborn`). |
| `datasets/MAD17.csv` | Dataset (224.729 filas, 2017, origen Madrid). Está en `.gitignore`. |
| `RAIA_target.png` | Imagen del Image Target para imprimir o enseñar en pantalla. |
| `unity/Assets/Scripts/GeoUtil.cs` | lat/lon ↔ punto de la esfera (radio 1, lat 0 / lon 0 hacia la cámara), rotación para poner una ciudad delante con el norte arriba y puntos del arco de la ruta. |
| `unity/Assets/Scripts/GlobusScript.cs` | Genera el globo (esfera UV con textura equirectangular), pone los marcadores de destino, dibuja las rutas como arcos (`LineRenderer`) y actualiza su color (`CanviarColorRutes`). |
| `unity/Assets/Scripts/GlobusControl.cs` | Gestos estables para RA: **1 dedo** mantiene el globo estático y solo toca para elegir la ciudad más cercana (`SeleccionarDestinoDesdeGlobus`); **2 dedos** arrastran para girar y pellizcan para zoom (x0,5–x3). En Editor/PC: clic izquierdo toca, clic derecho arrastra para girar y rueda para zoom. `mirarCamera` desactivado por defecto (evita vibraciones con Vuforia). |
| `unity/Assets/Scripts/DestinoScript.cs` | Datos de cada marcador de ciudad (IATA, nombre, lat, lon). |
| `unity/Assets/Scripts/PanellArrossegable.cs` | Panel inferior arrastrable (plegado / abierto) del móvil. |
| `unity/Assets/Scripts/ZonaSegura.cs` | Ajusta la UI a `Screen.safeArea` (notch, barra de navegación). |
| `unity/Assets/Scripts/VuelosApi.cs` | Cliente HTTP: conexión (`/estat`), destinos (globo + lista del panel), detalle con precios medios por aerolínea (`TextoAerolineas`), trayectoria, modo dual de predicción (`DropdownModo`: cabina por precio o precio por cabina con `DropdownCabina`, llamando a `/predecir` y `/predecir_aerolineas`), registra, colorea el arco (amarillo = Premium, azul/cian = Turista) y pinta el historial. Normaliza la URL escrita (añade `http://`) y guarda URL y último destino en `PlayerPrefs`. |
| `unity/Assets/Editor/CrearEscenaVuelos.cs` | Menús `RAIA > Crear escena vuelos` y `Crear escena vuelos AR`: crean prefabs, escena, UI móvil, referencias y la estructura Vuforia. |
| `unity/Assets/Textures/terra_nasa.jpg` | Textura de la Tierra 2048×1024, NASA Blue Marble (dominio público). |
| `unity/` | Proyecto Unity 6 (único): scripts, textura, escenas `Vuelos` y `VuelosAR`, Vuforia 11.4.4 y JsonNet. Hay que volver a añadirlo en Unity Hub desde esta ruta. |
| `unity/Assets/Tests/PlayMode/` | 17 tests de PlayMode headless (`ConnexioTests`, `GlobusTests` y `VuelosPlayTests`; los `AmbApi` necesitan la API en 8001). |
| `api/tests/test_api.py` y `streamlit/tests/test_panel.py` | Suite pytest con el MAD17 real: **82 passed, 5 skipped** (`python -m pytest api/tests` y `python -m pytest streamlit/tests` con la API en 8001). |

## Arquitectura

```
[Unity App - Android]  ⇄  [API REST - Python]  ⇄  [Streamlit App]
   HTTP + JSON             api/api.py :8001        panel_vuelos.py :8501
```

Unity envía datos por HTTP, la API los procesa con el modelo y Streamlit los visualiza y controla el modelo.

## Endpoints (`api/api.py`, puerto 8001)

### Para Unity (sin cambios)

| Método | Ruta | Devuelve |
|---|---|---|
| GET | `/estat` | Comprobación de que el servidor está vivo (`"estat":"ok"`) |
| GET | `/destinos` | Ciudades con lat/lon, pasajeros y % premium |
| GET | `/destinos/{iata}` | Valores típicos (tarifa, tasas, aerolíneas), `region` y `precios_aerolineas` (lista de `{aerolinea, tarifa_media, tarifa_min, tarifa_max, tarifa_turista, tarifa_premium}`) para precargar el formulario y mostrar precios al tocar el destino |
| GET | `/trayectoria/{iata}?puntos=40` | Puntos `[lon, lat]` del arco Madrid → destino (mismo formato que OpenRouteService) |
| POST | `/predecir` | Entrada `{destino, aerolinea, escalas, mes, tarifa_base, tasas, pasajeros, cuota_aerolinea}` (los tres últimos opcionales: si faltan, se usan los típicos del destino). Salida `{prob_premium, umbral, clase: "PREMIUM"\|"DISCOUNT_COACH"}` |
| POST | `/predecir_aerolineas` | Evalúa todas las aerolíneas principales de un destino en modo cabina (`tarifa_base`, devuelve `{modo: "cabina", umbral, clase_global, aerolineas}`, con `clase_global` = `"PREMIUM"` si alguna aerolínea es Premium o `"DISCOUNT_COACH"` si no) o en modo precio (`cabina` `0`/`1`, devuelve `{modo: "precio", cabina, clase_global, precio_base_estimado, precio_total_estimado, precio_base_min, precio_base_max, aerolineas}`) |
| POST | `/registrar` | Lo mismo que `/predecir` y lo guarda en `registro.json` |
| GET | `/historial` | Vuelos registrados (los lee también el panel) |
| DELETE | `/historial` | Borra el historial |

Errores: destino inexistente o sin coordenadas → 404; aerolínea desconocida → 400.

### Fusionados de Estrategia 1 (para el panel)

Misma forma de petición y respuesta que en el backend original de Xavier (borrado del repo; sigue en el historial de git y en su Drive), salvo el nombre de `/predecir_vuelo`.

| Método y ruta | Entrada | Salida |
|---|---|---|
| `GET /quienes_somos` | — | `{titulo, que_hacemos, casos_uso:[{titulo, descripcion}], arquitectura}` |
| `GET /metadata` | — | `{cargado, filas_totales, sample_actual, regiones, aerolineas}` |
| `POST /cargar_y_entrenar` | `multipart/form-data`: `sample_size` (int; `0` = completo) y `file` (CSV, opcional) | `{mensaje, filas_totales, muestra_entrenada, auc_rf, umbral_optimo, regiones, aerolineas}`. Reentrena y cambia el modelo y los códigos de región/aerolínea que usa también `/predecir` (Unity); si falla, 400 y el modelo anterior sigue activo |
| `POST /predecir_vuelo` | JSON `{base_fare?, cabina?, taxes, stops, passengers, airline_share, region, airline, month}` | Con `base_fare`: `{modo: "cabina", clasificacion, prediccion_binaria, probabilidad, umbral_optimo, auc_rf, explicacion}`. Con `cabina` (`0` o `1`, sin `base_fare`): `{modo: "precio", cabina, precio_base_estimado, precio_total_estimado, explicacion}`. Es el `POST /predecir` de Xavier, renombrado porque `/predecir` es el de Unity |
| `POST /grafico` | JSON `{tipo_grafico, vuelo:{...}}` | `{imagen_b64, intro, interpretacion, (tabla), (auc_mean/auc_std/f1_mean/f1_std)}` |

`tipo_grafico` válidos: `roc_sensibilidad`, `comparativa_modelos`, `matriz_importancia`, `heatmap`, `cross_validation`. `clasificacion` es `"CABINA PREMIUM (1)"` o `"DISCOUNT COACH (0)"`. Detalles: se entrenan 7 clasificadores y un `RandomForestRegressor` (`price_model`) al arrancar (~20 s); el estado vive en memoria y es único para todos los endpoints; en `/predecir_vuelo` `region`/`airline` desconocidos se mapean a 0 sin error (en el `/predecir` de Unity, aerolínea desconocida da 400).

### Modelo común (Estrategia 1)

`Premium_Cabin = Cabin Class != 'Discount Coach'` (target). Variables, en este orden: `Avg. Base Fare(USD)`, `Taxes_USD`, `Num_Stops`, `Passengers`, `Airline Share`, `Region_Code`, `Airline_Code`, `Month` (sin `Cabin Class`, ingresos ni `PPDEW`, para evitar data leakage). Muestra estratificada de 30.000 filas, split 70/30 (`random_state=42`), `StandardScaler`, `RandomForestClassifier(n_estimators=100, criterion='entropy', max_depth=10, random_state=1)` y umbral de Youden. Además se entrena un `RandomForestRegressor` (`price_model`) para estimar `Avg. Base Fare(USD)` a partir de `Premium_Cabin` y las 7 variables de vuelo restantes. `procesar_csv_bytes` autodetecta el separador (`,` o `;`), limpia comillas dobles, decimales con coma y espacios en los nombres de columna.

## Flujo de una petición (clic en NYC)

1. Toque con 1 dedo en el globo (`GlobusControl` → `VuelosApi.SeleccionarDestinoDesdeGlobus("NYC")`, sin girar el globo) o selección en la lista del panel (`SeleccionarDestino("NYC")`, que sí gira el globo).
2. `GET /destinos/NYC` → JSON con `region`, aerolíneas, `precios_aerolineas` y valores típicos → se rellenan desplegable, tarifa y la lista de precios medios por aerolínea (`TextoAerolineas`).
3. `GET /trayectoria/NYC?puntos=40` → `coordinates` → un `PuntoRuta` por punto, colocado con `GeoUtil`.
4. Predecir → en modo cabina llama a `POST /predecir` y `POST /predecir_aerolineas` (muestra PREMIUM/TURISTA por aerolínea y colorea el arco en amarillo si alguna aerolínea da Premium, o azul/cian si todas dan Turista); en modo precio llama a `POST /predecir_aerolineas` con `cabina` (`0`/`1`) y muestra la tarifa base/total estimada y por aerolínea.
5. Registrar → `POST /registrar`; Ver historial → `GET /historial` y dibuja cada trayectoria (amarillo = premium, azul = turista).

## Pruebas realizadas

**Estado actual (MAD17 real):**
- `python -m pytest api/tests` + `python -m pytest streamlit/tests` (con la API en 8001): **82 passed, 5 skipped**.
- Unity PlayMode headless (`ConnexioTests`, `GlobusTests`, `VuelosPlayTests`, con la API en 8001): **17/17 passed**.

**Antes de la fusión (MAD17 real, 225 y 292 destinos):**
- 1800 → PREMIUM (0,925), 250 → DISCOUNT_COACH (0,143) para NYC; LON, MIA y BUE también correctos. `/trayectoria/NYC` = 5768 km, 40 puntos. `/registrar` ×2 y `/historial` OK. `/destinos` → 292 destinos (97,59 % de pasajeros).
- Backend de los compañeros por separado: `/metadata` `cargado:true`, 224.729 filas, AUC 0,911, umbral 0,3051.
- Unity PlayMode (3 tests, headless, `-runTests -testPlatform PlayMode`, con 225 destinos): clic en NEW YORK → 5768 km y 40 puntos; 1800 → PREMIUM 92,7 %; 250 → TURISTA 14,9 %; API apagada → mensaje sin excepción; `VuelosAR` carga con `MapaRoot` hijo de `ImageTarget`, sin Main Camera, 64 tiles. (Versión anterior al globo 3D; los tests actuales están en la tabla de ficheros.)
- Con un CSV sintético se vio además que un destino inexistente da 404, uno sin coordenadas 404 y una aerolínea desconocida 400.

## Lo que NO está probado

- Prueba conjunta a mano con Unity abierto (registrar en Unity y ver el vuelo en el panel) y reentrenar con un CSV distinto del MAD17 y comprobar Unity después: no se ha hecho a mano.
- Los ficheros originales de Xavier (`estrategia1_*`) se borraron del repo (siguen en el historial de git y en su Drive).
- Render con cámara (se corrió `-nographics`), clics reales con ratón/táctil, Vuforia con cámara real (falta licencia y aceptar el Developer Agreement), build Android y móvil.
- Los últimos 67 destinos de `datasets/destinos.csv` (`BLL`..`CUC`) tienen coordenadas aproximadas, sin contrastar (ver Referencias).

### Asistente IA (Ollama), de `xat_ollama` de clase

| Método y ruta | Entrada | Salida |
|---|---|---|
| `POST /xat` | JSON `{missatges:[{role:"user"\|"assistant", content}], vuelo?}`; `vuelo` tiene el cuerpo de `/predecir` (opcional). Lo usa el panel de Streamlit (Unity ya no tiene chat; antes lo enviaba `ClientXatApi.cs`, sin `vuelo`) | `{resposta}` |

Errores: lista vacía, `content` vacío o `role` distinto de `user`/`assistant` → 422; contenido solo con espacios o último mensaje que no es de `user` → 400; `vuelo` con destino inexistente → 404 y aerolínea desconocida → 400 (de `/predecir`); Ollama caído, modelo sin descargar o respuesta vacía → 502. La instrucción de sistema la construye el backend (proyecto MAD17, Premium vs Discount Coach, variables, AUC y umbral actuales de `STATE`, y con `vuelo`: destino, probabilidad y clase). Variables de entorno opcionales: `OLLAMA_URL` (por defecto `http://127.0.0.1:11434/v1/`) y `OLLAMA_MODEL` (por defecto `llama3.2`). Requisito: `ollama serve` y `ollama pull llama3.2`.

Alcance: el asistente solo habla del proyecto (vuelos desde Madrid, destinos, aerolíneas, tarifas, predicción Premium/Discount Coach, modelo y app). La instrucción de sistema incluye las reglas y una frase fija de rechazo (`REHUSO` en `api/api.py`) con ejemplos; cualquier otro tema o intento de ignorar las reglas recibe esa frase en el idioma del usuario.

Panel: página *Asistente IA* (historial en `st.session_state`, `st.chat_message`, `st.chat_input`, spinner, errores y tiempo de respuesta; casilla para adjuntar el vuelo de *Predicción*).

---

## Referencias

**Aviso importante:** no se ha copiado código de ningún repositorio. Todo el código nuevo está escrito en esta sesión. Cuando una parte se apoya en una fórmula o documentación pública, se cita aquí. Las URLs se comprobaron con una petición (todas respondían 200), pero **no se ha leído su contenido en detalle**: úsalas como punto de partida y revísalas si las citáis en el informe.

### Código que no es de clase

| Qué | Dónde está | De dónde sale |
|---|---|---|
| `POST /xat` y página *Asistente IA* | `api/api.py` (sección 7), `streamlit/panel_vuelos.py` | **De clase:** `streamlit/xat_ollama/api.py` (cliente `OpenAI`/`APIError`, `MODEL`, `Missatge`, `EntradaXat`, validaciones 400, 502, `{"resposta"}`) y `app.py` (historial, `chat_message`, `chat_input`, spinner, errores, tiempo). Añadido por nosotros: instrucción de sistema del proyecto, campo `vuelo`, variables `OLLAMA_*` y mensajes en español. Docs: https://docs.ollama.com/api/openai-compatibility |
| Trayectoria como arco de círculo máximo (interpolación esférica) | `api/api.py`, función `gran_circulo` | Fórmula estándar ("slerp"): https://en.wikipedia.org/wiki/Slerp , "Intermediate points on a great circle" en https://www.movable-type.co.uk/scripts/latlong.html y https://www.edwilliams.org/avform147.htm. Implementada a partir de la fórmula |
| Coordenadas esféricas del globo | `unity/Assets/Scripts/GeoUtil.cs` | lat/lon → (cos·sin, sin, −cos·cos) y su inversa con `Asin`/`Atan2`: https://en.wikipedia.org/wiki/Spherical_coordinate_system |
| Textura de la Tierra | `unity/Assets/Textures/terra_nasa.jpg` | NASA Blue Marble, *Land Surface, Shallow Water, and Shaded Topography* (dominio público, sin atribución obligatoria): https://commons.wikimedia.org/wiki/File:Land_shallow_topo_2048.jpg. Sustituye a los tiles de OpenStreetMap, que obligaban a mostrar "© OpenStreetMap contributors". |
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

### Campo `fuente` de `/destinos`
`GET /destinos` y `GET /destinos/{iata}` añaden `"fuente": "csv"|"ollama"` (cambio aditivo: el resto de claves no cambia, el contrato de Unity sigue igual). El panel Streamlit lo muestra como columna en la tabla de destinos.

### Coordenadas de `datasets/destinos.csv`

- **Primeras 79 ciudades:** escritas de memoria y contrastadas con **GeoNames, fichero `cities15000`** (ciudades de más de 15.000 habitantes, licencia CC BY 4.0): https://download.geonames.org/export/dump/ y https://www.geonames.org/. Coinciden todas; diferencia máxima 14,7 km (Dubái), la mayoría por debajo de 5 km. En el globo (radio 1 ≈ 6.371 km) no se nota.
- **149 destinos añadidos con el MAD17 real** (los siguientes por pasajeros; cobertura 63 % → 95,9 %): coordenadas de GeoNames `cities15000`, buscando la ciudad por nombre y país (p. ej. `TCI` = Santa Cruz de Tenerife, `ACE` = Arrecife, `EAP` = Basel). Aquí no hay contraste independiente porque la coordenada sale del propio GeoNames. Billund no está en `cities15000` y se omitió.
- **Últimos 67 destinos añadidos** (últimas 67 líneas de `datasets/destinos.csv`, de `BLL` a `CUC`; cobertura final 97,59 %): coordenadas **aproximadas del centro de ciudad, escritas de memoria, NO comprobadas contra GeoNames**. Si se citan en un informe, hay que contrastarlas antes.
- Los códigos IATA de ciudad como `LON`, `NYC` o `TYO` agrupan varios aeropuertos y se usa el centro de la ciudad. Se comprobó el país para no confundir ciudades homónimas (Santiago de Chile y Santiago de Compostela). No se usó OurAirports porque sus datos son por aeropuerto. La fuente a citar para los 228 primeros es GeoNames (CC BY 4.0).

### Alternativas descartadas (solo mencionadas)

- Cesium for Unity: https://cesium.com/platform/cesium-for-unity/
- Google Photorealistic 3D Tiles: https://developers.google.com/maps/documentation/tile/3d-tiles
- OpenSky Network (vuelos en directo): https://openskynetwork.github.io/opensky-api/rest.html
