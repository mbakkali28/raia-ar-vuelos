# Explicación: qué es el proyecto, qué se ha hecho y cómo encaja

Documentos del proyecto (carpeta `docs/`, fuera de git): esta explicación (qué y por qué), `GUIA_PASO_A_PASO.md` (cómo montarlo y lanzarlo) y `DOCUMENTACIO.md` (qué hace cada fichero, endpoints, referencias).

## 1. La idea del proyecto

**"Mapa mundi de vuelos desde Madrid en RA":** un globo terráqueo 3D (textura NASA Blue Marble) que flota sobre un Image Target (Vuforia); **1 dedo** mantiene el globo estático para tocar destinos con precisión y **2 dedos** lo giran o hacen zoom. Cada destino del dataset es un punto que se puede tocar (o elegir en la lista del panel). Al tocarlo, Unity dibuja la trayectoria Madrid → destino, pide a la API los valores típicos y precios medios por aerolínea, y la IA permite tanto predecir si el billete sería **Premium o Turista** dado un precio como estimar la **tarifa base y total** dada una cabina. Cada vuelo consultado se puede **registrar** y se vuelve a dibujar con su trayectoria.

Se parte de lo que ya estaba hecho en **Estrategia 1** (Drive del grupo, `Proyecto > Estrategia1_CabinClass`):

- `datasets/MAD17.csv`: 224.729 filas de vuelos con origen **Madrid** en 2017 (ciudad y región de destino, aerolínea, escalas, mes, pasajeros, tarifa base y total).
- Un **Random Forest** que predice si un billete es **Cabina Premium** (Business, First, Premium Coach) o **Discount Coach**, con umbral óptimo de Youden.
- Un panel **Streamlit** y un backend **FastAPI** de los compañeros (ahora fusionados en `api/api.py` y `streamlit/panel_vuelos.py`).

Lo que aporta esta parte: coordenadas de los destinos, trayectorias, registro de vuelos y la app de Unity con RA que lo consume.

**Por qué no "Google Earth en Unity":** no se puede meter Google Earth en Unity; lo más parecido (Google Photorealistic 3D Tiles + Cesium for Unity) es tecnología no vista en clase, con clave de API con facturación y demasiado pesada para móvil. Los vuelos en directo (OpenSky, FlightRadar24) añaden límites y cuentas y no usan la IA que ya tenemos. La versión reducida cubre lo mismo (registrar vuelos y marcar trayectorias) con lo visto en clase.

**Qué se reutiliza de clase (nada nuevo en el código que se ejecuta):** `UnityWebRequest` GET/POST con JSON (Newtonsoft), tiles OSM y fórmulas Slippy Map, estructura del paquete `MapaMetro` (un prefab por punto, `OnMouseDown`, `Instantiate` por cada `[lon, lat]`), `PlayerPrefs`, Vuforia Image Target, FastAPI y Streamlit. Única adaptación: `GeoUtil.cs` usa las mismas fórmulas de OSM **sin el `Floor`** porque la resta lineal de `MapLocation()` solo vale dentro de un tile (mapa mundi a zoom 3, 64 tiles).

## 2. Arquitectura: una API y un panel (fusión con Estrategia 1)

Al principio había dos backends (el mío para Unity y el de Xavier) y dos Streamlit, porque mi API se hizo sin conocer lo que habían subido los compañeros. Ahora están **fusionados** y la arquitectura es la que pide la asignatura:

```
[Unity App - Android]  ⇄  [API REST - Python]  ⇄  [Streamlit App]
   unity/ (Vuforia)        api/api.py :8001        streamlit/panel_vuelos.py :8501
```

- **Una sola API** `api/api.py` (puerto **8001**) sirve a Unity y al panel. Mantiene los endpoints de Unity (`/estat`, `/destinos`, `/trayectoria`, `/predecir`, `/registrar`, `/historial`) y suma `/predecir_aerolineas` junto con los de Xavier: `/quienes_somos`, `/metadata`, `/cargar_y_entrenar`, `/grafico` y `/predecir_vuelo` (su `POST /predecir`, con cuerpo en inglés, se llama `/predecir_vuelo` porque `/predecir` es el de Unity). `procesar_csv_bytes` autodetecta `,` o `;` y limpia espacios en los nombres de columna.
- **Un solo estado de modelo:** el Random Forest, el umbral de Youden y el `RandomForestRegressor` (`price_model`, para estimar `Avg. Base Fare(USD)` a partir de la cabina) que usa Unity son los mismos que usan `/predecir_vuelo`, `/predecir_aerolineas` y `/grafico`. Si se reentrena desde el panel (`/cargar_y_entrenar`, con otro tamaño de muestra o un CSV), cambia el modelo que usa Unity y también los códigos de región y aerolínea de `/predecir`. El pipeline es el mismo de Estrategia 1 (mismas 8 variables, muestra de 30.000, split 70/30 con semilla 42, `StandardScaler`, Random Forest y umbral de Youden).
- **Un solo panel** `streamlit/panel_vuelos.py` (puerto **8501**) que habla solo con la API (no entrena nada). Páginas: *Quiénes somos* (sin `subtitulo`), *Estadísticas* (gráficos de Xavier vía `/grafico`), *Control del modelo* (reentrenar y ver AUC y umbral), *Predicción* (dos modos: predecir cabina desde tarifa base o estimar tarifa desde cabina), *Vuelos registrados* y *Asistente IA* (se refresca solo cada 3 s y muestra los vuelos que se registran desde Unity).
- **Asistente IA (Ollama):** `POST /xat` en la misma API y la página *Asistente IA* del panel. Es el código de clase `streamlit/xat_ollama/api.py` y `app.py` (cliente `OpenAI` apuntando a `http://127.0.0.1:11434/v1/`, `MODEL = "llama3.2"`, modelos `Missatge`/`EntradaXat`, validaciones 400/422, 502 si Ollama falla, respuesta `{"resposta": ...}`), con tres cambios: la instrucción de sistema la define el backend con el contexto del proyecto (MAD17, Premium vs Discount Coach, AUC y umbral actuales del modelo, variables), el mensaje de error va en español y el campo opcional `vuelo` (mismo cuerpo que `/predecir`) añade al contexto destino, probabilidad y clase. **El asistente está limitado al proyecto:** solo responde sobre los vuelos desde Madrid, el modelo y la app; ante cualquier otro tema contesta con una frase fija de rechazo ("Solo puedo responder preguntas sobre los vuelos desde Madrid de este proyecto."). Unity puede enviar solo `{"missatges":[...]}`. **Requisito:** `ollama serve` y `ollama pull llama3.2` (con `OLLAMA_URL`/`OLLAMA_MODEL` se puede cambiar servidor y modelo). Si Ollama no está, `/xat` da 502 y el resto de la API sigue funcionando.
- **Arranque más lento:** la API entrena los 7 modelos y la validación cruzada al arrancar, unos 20 s.
- **Ficheros de Xavier:** sus originales (`estrategia1_FastAPI_cabinclass.py` y `estrategia1_streamlitAPI_cabinclass.py`) se borraron del repo porque ya están fusionados. Siguen en el historial de git y en su Drive.

Unity usa por defecto `http://127.0.0.1:8001`. Estructura: `api/`, `streamlit/`, `datasets/` (`MAD17.csv`) y `unity/`.

### Correspondencia con las fases del curso

| Fase | Qué hay en el proyecto |
|---|---|
| 1. Introducció | Idea "mapa mundi de vuelos desde Madrid en RA" y por qué no Google Earth (sección 1) |
| 2. Disseny | Arquitectura Unity ⇄ API ⇄ Streamlit (arriba), contrato de endpoints en `DOCUMENTACIO.md` |
| 3. IA amb Python | `MAD17.csv` + Random Forest de Estrategia 1 con umbral de Youden, en `api/api.py` |
| 4. Unity RA | `unity/`: globo 3D, destinos tocables, rutas en arco, escenas `Vuelos` y `VuelosAR` con Vuforia |
| 5. Streamlit | `streamlit/panel_vuelos.py`: panel docente con estadísticas y control del modelo |
| 6. Integració | Unity, API y Streamlit conectados: un vuelo registrado en Unity aparece en el panel en unos segundos |
| 7. Presentació | Pendiente (la preparáis vosotros); esta documentación sirve de base |

**Vuforia es correcto:** es lo que pide el tutorial del curso *Tutorial 2. Aplicació de Realitat Augmentada amb Vuforia* (paquete 11.4.4 y PDF *First AR App* de la profe). No se usa AR Foundation.

## 3. Qué se ha hecho

- **API** (`api/api.py`, `datasets/destinos.csv`, `api/faltan_destinos.py`) y panel (`streamlit/panel_vuelos.py`): una API con los endpoints de Unity y los de Estrategia 1, y un único panel Streamlit. Si el cliente no envía pasajeros, cuota o escalas, se usan los valores típicos del destino (con los defectos fijos, NYC a tarifa 250 salía PREMIUM por sesgo, no por el modelo).
- **Cobertura de destinos:** el MAD17 tiene 2016 códigos de destino (de aeropuerto, no solo de ciudad). `datasets/destinos.csv` tiene ahora **292 destinos (97,59 % de los pasajeros)**; 1724 códigos poco frecuentes siguen sin coordenadas y la API los ignora. Se arregla añadiendo una línea `iata,lat,lon`. Origen de las coordenadas en `DOCUMENTACIO.md`, sección Referencias. Además `api/geo_ollama.py` (`--max N`, `--dry-run`) pide a Ollama las coordenadas de los códigos que faltan y las guarda en `datasets/destinos_ollama.csv`; `/destinos` las incluye con `"fuente": "ollama"` (las de `destinos.csv` llevan `"csv"` y siempre ganan). Son **aproximadas y sin verificar**.
- **Unity** (`unity/`, Unity 6000.6, plantilla Universal 3D): scripts, textura del globo, JsonNet, TMP, y el script de editor `CrearEscenaVuelos.cs` (menú **RAIA > Crear escena vuelos** y **Crear escena vuelos AR**) que monta prefabs, escena, UI móvil (panel inferior arrastrable con `DropdownModo`, `DropdownCabina` y `TextoAerolineas`) y referencias. Escenas `Vuelos` (sin RA, para probar) y `VuelosAR`. `activeInputHandler` en "Both" porque la plantilla Unity 6 solo trae el Input System nuevo y `OnMouseDown` necesita el antiguo.
- **Revisión del C#** por robustez y estabilidad en RA: `TryParse` en la tarifa, protección con desplegable vacío, error de trayectoria visible en la UI, recarga de destinos al cambiar la URL, composición unificada del texto de información (`ActualitzarInfo`), precios medios por aerolínea al tocar un destino (`TextoAerolineas`), modo dual de predicción con evaluación por aerolínea y coloración de arcos (amarillo = Premium, azul/cian = Turista), y control táctil estable (**1 dedo** mantiene el globo estático para tocar destinos; **2 dedos** rotan y hacen zoom; en Editor: clic izquierdo toca, clic derecho gira, rueda zoom).
- **Vuforia** (según el PDF *First AR App*): paquete 11.4.4 copiado a `Packages/` y añadido a `manifest.json`; escena `VuelosAR` con ARCamera, ImageTarget (`RAIA_target.png`, generada por mí) y el `Globus` hijo del target (flota a 0,6 × el ancho del target, diámetro 0,9 × el ancho, zoom con pellizco hasta ×3; `mirarCamera = false` por defecto para evitar vibraciones con el tracking AR). Build Settings: `VuelosAR` primero, `Vuelos` segunda.

## 4. Qué tienes que hacer tú

1. Abrir `unity/` en Unity (Unity Hub: Add > project from disk, ruta `unity/`) y comprobar a mano que la escena se ve bien (UI, esferas, clic con ratón).
2. **Vuforia:** aceptar el *Developer Agreement*; pegar la licencia en ARCamera → *Open Vuforia Engine configuration* → *Add license* (no en ningún fichero); probar con la cámara enseñando `RAIA_target.png` y ajustar posición/escala del `Globus` si hace falta.
3. Build Android si se pide (*Allow downloads over HTTP*, ya activado por el script; URL `http://IP_DEL_PC:8001`).
4. Decidir qué se entrega (por ejemplo, el `.tgz` de Vuforia pesa 138 MB y `MAD17.csv` es de vuestro Drive) y revisar la sección Referencias de `DOCUMENTACIO.md`.
5. Confirmar con la profe que Estrategia 1 (Random Forest) cuenta como modelo de IA, si se entrega el script de editor `CrearEscenaVuelos.cs`, que no se vio en clase.

## 5. Qué NO se ha probado (honesto)

Hecho con el `MAD17.csv` real:
- `python -m pytest api/tests` + `python -m pytest streamlit/tests` (con la API en marcha en 8001): **82 passed, 5 skipped**.
- Unity PlayMode headless (`ConnexioTests`, `GlobusTests`, `VuelosPlayTests`, con la API en 8001): **17/17 passed**.

**No probado:**
- **Prueba conjunta a mano** Unity ⇄ API ⇄ panel con Unity real: que un vuelo registrado desde Unity aparezca en "Vuelos registrados" no se ha comprobado a mano con Unity abierto (solo con los tests automáticos de API y panel).
- Reentrenar desde el panel con un CSV propio distinto del MAD17 y comprobar después a mano que Unity sigue funcionando: no se ha hecho.
- **Últimos 67 destinos de `datasets/destinos.csv`** (de `BLL` a `CUC`): coordenadas aproximadas del centro de ciudad escritas de memoria, **sin contrastar con GeoNames**. Los 149 anteriores sí salen de GeoNames.
- Render con cámara (las pruebas fueron con `-nographics`), clics reales con ratón o táctil, detección de Vuforia con cámara real (falta licencia), build Android y móvil.

## 6. Qué no es de clase (auditoría)

- **Código que se ejecuta:** nada nuevo. `requirements.txt` solo suma `python-multipart`, `matplotlib` y `seaborn` por los endpoints de Estrategia 1 (gráficos y reentrenamiento con CSV) y `openai` (cliente de Ollama, como en `xat_ollama`). Lo no dado en clase está citado en `DOCUMENTACIO.md` (Referencias): fórmula del círculo máximo, Slippy Map sin `Floor`, `FindFirstObjectByType` (Unity 6) y coordenadas de GeoNames.
- **Herramientas auxiliares mías:** `CrearEscenaVuelos.cs` (API de editor; si no se entrega, la escena se monta a mano con la Parte B de la guía), tests de PlayMode, `AppTest`, Pillow y `curl`, y `faltan_destinos.py`.
- **Credenciales:** el PDF *First AR App* incluye un usuario y contraseña del portal Vuforia. No se han copiado a ningún fichero.
