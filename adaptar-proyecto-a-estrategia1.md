# Contexto para el agente: adaptar el proyecto a lo que han hecho los compañeros (Estrategia 1)

Este documento es para ti, agente de código. Mi proyecto actual (`raia-ar-vuelos/`: Unity + `api/api.py`) se hizo **sin conocer** lo que han subido mis compañeros. Aquí tienes qué han hecho, cómo se lanza y qué hay que cambiar en mi proyecto para que encaje. Compara siempre con el código real antes de tocar nada.

Origen: carpeta de Drive `RAIA > Proyecto > Estrategia1_CabinClass` (autor: Xavier). Yo no he modificado nada allí.

---

## 1. Qué han hecho los compañeros

Problema: clasificación binaria sobre vuelos con origen en Madrid en 2017 (`MAD17.csv`): ¿el registro es **Cabina Premium** (Business, First, Premium Coach → 1) o **Discount Coach** (→ 0)? Un 30,09 % de los registros son premium.

Hay dos partes:

1. **Backend FastAPI** (`estrategia1_FastAPI_cabinclass.py`): entrena 7 modelos al arrancar, usa Random Forest + umbral óptimo de Youden para predecir, y genera gráficos como PNG en base64.
2. **Frontend Streamlit** (`estrategia1_streamlitAPI_cabinclass.py`): cliente que llama al backend por HTTP (`requests`). Cuatro botones en la barra lateral: Quiénes somos, Cargar CSV y muestra, Características del vuelo, Gráficos y resultados.

También hay una versión Streamlit autónoma (sin API) y el script de clase original; no hacen falta para integrar.

### Dataset `MAD17.csv`
- 224.729 filas, 33 columnas, ~51 MB. **Formato raro**: cada fila entera va entre comillas dobles (con `""` dentro) y los decimales llevan coma. Por eso la carga hace: quitar comillas externas por línea, `replace('""','"')`, y `pd.read_csv(..., decimal=',')`. Mi `api.py` ya replica esta carga (copiada de ellos).
- Columnas constantes que se eliminan: `Origin Airport`, `Origin City Name`, `Origin Country Name`, `Origin Region Name`, `YEAR_STR`.
- Columnas usadas: `Itinerary` (NON-STOP/ONE-STOP/TWO-STOP/THREE-STOP), `Destination City` (código IATA de ciudad, p. ej. `NYC`, `LON`), `Destination Region Name`, `Marketing Airline` (IATA, p. ej. `IB`), `Cabin Class`, `Airline Share`, `Month`, `Passengers`, `Avg. Base Fare(USD)`, `Avg. Total Fare(USD)`.

### Ingeniería de atributos (idéntica en backend y en mi api.py)
- `Premium_Cabin = Cabin Class != 'Discount Coach'` (target)
- `Num_Stops` = mapa 0..3 desde `Itinerary`
- `Taxes_USD = Avg. Total Fare − Avg. Base Fare`
- `Region_Code` y `Airline_Code` = `.astype('category').cat.codes`
- **Features, en este orden**: `Avg. Base Fare(USD)`, `Taxes_USD`, `Num_Stops`, `Passengers`, `Airline Share`, `Region_Code`, `Airline_Code`, `Month`
- Sin `Cabin Class`, ingresos ni `PPDEW` (evitan data leakage).

### Modelo
- Muestra estratificada de 30.000 filas (`random_state=42`), luego split 70/30 estratificado (`random_state=42`), `StandardScaler` ajustado solo con train.
- `RandomForestClassifier(n_estimators=100, criterion='entropy', max_depth=10, random_state=1)`.
- Umbral = punto de la ROC que maximiza `tpr − fpr` (Youden), ~0,28 (el código arranca con 0,28 y se recalcula al entrenar). Clasifica premium si `prob >= umbral`.
- Además entrena Logistic Regression, Naive Bayes, k-NN, Decision Tree, AdaBoost y MLP solo para la tabla comparativa, y hace 5-fold CV del RF.

### Cómo se lanza (puertos)
Backend (el nombre de módulo para uvicorn es el nombre del fichero sin `.py`):
```
uvicorn estrategia1_FastAPI_cabinclass:app --reload --port 8000
```
Streamlit (en otra terminal):
```
streamlit run estrategia1_streamlitAPI_cabinclass.py
```
- FastAPI: **8000** (el frontend lo tiene fijo: `API_URL = "http://127.0.0.1:8000"`). Streamlit: **8501** por defecto.
- Ojo: el mensaje de error del frontend dice `uvicorn backend_fastapi:app`, nombre antiguo que no existe; usa el comando de arriba.
- Al arrancar busca `MAD17.csv` en `../datasets/MAD17.csv` y, si no, en el directorio actual. Con el CSV junto al `.py` y ejecutando desde esa carpeta funciona.
- Entrena al arrancar, así que el primer arranque tarda (7 modelos + CV); hasta que acaba, `/metadata` no responde.
- Dependencias: `fastapi uvicorn python-multipart pandas numpy scikit-learn matplotlib seaborn streamlit requests`. **`python-multipart` es obligatorio** (usan `Form` y `UploadFile`). El frontend usa `width="stretch"` en botones/imágenes, así que necesita un Streamlit reciente (si falla: `pip install -U streamlit`).

---

## 2. Endpoints del backend de los compañeros

| Método y ruta | Entrada | Salida |
|---|---|---|
| `GET /quienes_somos` | — | `{titulo, subtitulo, que_hacemos, casos_uso:[{titulo, descripcion}], arquitectura}` |
| `GET /metadata` | — | `{cargado, filas_totales, sample_actual, regiones:[...], aerolineas:[...]}` (si no hay datos: `cargado:false`) |
| `POST /cargar_y_entrenar` | `multipart/form-data`: `sample_size` (int; `0` = dataset completo) y `file` (CSV, opcional) | `{mensaje, filas_totales, muestra_entrenada, auc_rf, umbral_optimo, regiones, aerolineas}` |
| `POST /predecir` | JSON `VueloRequest` (abajo) | `{clasificacion, prediccion_binaria, probabilidad, umbral_optimo, auc_rf, explicacion}` |
| `POST /grafico` | JSON `{tipo_grafico, vuelo:{...VueloRequest}}` | `{imagen_b64, intro, interpretacion, (tabla), (auc_mean/auc_std/f1_mean/f1_std)}` |

`VueloRequest` (JSON, nombres en inglés/snake_case):
```json
{"base_fare": 950.0, "taxes": 210.0, "stops": 1, "passengers": 15.0,
 "airline_share": 35.0, "region": "NORTH AMERICA", "airline": "IB", "month": 7}
```
`tipo_grafico` válidos: `roc_sensibilidad`, `comparativa_modelos`, `matriz_importancia`, `heatmap`, `cross_validation`. `imagen_b64` es un PNG (dpi 140) en base64.

`clasificacion` es el texto `"CABINA PREMIUM (1)"` o `"DISCOUNT COACH (0)"`; `probabilidad` y `umbral_optimo` van en 0–1.

Características del backend: el estado vive en un dict global en memoria (`STATE`); `region`/`airline` desconocidos se mapean a código `0` sin error; no hay CORS configurado; no hay `/destinos`, ni coordenadas, ni trayectorias, ni registro de vuelos.

Valores de ejemplo del frontend (útiles para pruebas): low-cost europeo `{base_fare 95, taxes 45, stops 0, passengers 450, airline_share 42, region "WESTERN EUROPE", airline "FR", month 5}`, corporativo `{2150, 380, 0, 12, 55, "NORTH AMERICA", "AA", 10}`.

---

## 3. Mi proyecto actual (qué hay) y diferencias

`raia-ar-vuelos/api/api.py` (FastAPI, puerto 8000 en mi guía) ya reproduce **el mismo pipeline y modelo** (mismas features, mismo split/semilla, mismo RF, mismo Youden), pero solo RF, sin los otros 6 modelos ni gráficos. Lo añadido es para Unity: coordenadas, trayectorias de círculo máximo y registro de vuelos.

Mis endpoints: `GET /estat`, `GET /destinos`, `GET /destinos/{iata}`, `GET /trayectoria/{iata}?puntos=40`, `POST /predecir`, `POST /registrar`, `GET /historial`, `DELETE /historial`. Mi `POST /predecir` recibe `{destino, aerolinea, escalas, mes, tarifa_base, tasas, pasajeros, cuota_aerolinea}` y devuelve `{prob_premium, umbral, clase: "PREMIUM"|"DISCOUNT_COACH"}`. Unity (`unity/Scripts/VuelosApi.cs`) consume exactamente esos endpoints y esas claves.

### Choques y diferencias a resolver

1. **Mismo puerto 8000.** No pueden correr los dos a la vez en el mismo puerto.
2. **Misma ruta `POST /predecir` con cuerpos distintos** (claves en español en la mía, en inglés en la suya; respuesta distinta). Si se fusionan, hay que renombrar una.
3. **Claves distintas** (mi API → la suya): `destino`→`region` (yo derivo la región con la moda de `Destination Region Name` del destino; ellos piden la región directamente), `aerolinea`→`airline`, `escalas`→`stops`, `mes`→`month`, `tarifa_base`→`base_fare`, `tasas`→`taxes`, `pasajeros`→`passengers`, `cuota_aerolinea`→`airline_share`. Respuesta: `prob_premium`→`probabilidad`, `umbral`→`umbral_optimo`, `clase`→`clasificacion` (con los textos largos de arriba) y ellos añaden `prediccion_binaria`, `auc_rf`, `explicacion`.
4. **Dataset**: yo busco `MAD17_PATH` (variable de entorno), `api/MAD17.csv`, `../datasets/MAD17.csv`, `MAD17.csv`; ellos solo `../datasets/MAD17.csv` y `MAD17.csv` en el directorio actual. Yo hago `dropna(subset=["Num_Stops"])`; ellos no.
5. **Errores**: yo devuelvo 400 si la aerolínea es desconocida; ellos usan código 0 en silencio.
6. **Reentrenar**: ellos permiten subir otro CSV y reentrenar en caliente (`/cargar_y_entrenar`), recalculando los códigos. Yo cargo una sola vez al importar el módulo. Unity no necesita esto.
7. **Arranque**: el suyo tarda más (7 modelos + CV); el mío solo entrena el RF.
8. **Dependencias**: la mía no necesita matplotlib/seaborn/python-multipart; la suya sí. Mi `requirements.txt` no las incluye.
9. **Coordenadas**: solo mi proyecto las tiene (`destinos.csv`). Sus datos no traen lat/lon.

---

## 4. Qué hacer (recomendación)

**Opción A (recomendada, mínimo riesgo): dos procesos, cada uno en su puerto.**
- Dejar `api.py` como API de Unity, pero en el puerto **8001**: `uvicorn api:app --host 0.0.0.0 --port 8001 --reload`.
- Dejar el backend de Xavier tal cual en 8000 y su Streamlit en 8501 (sin tocar sus ficheros).
- En Unity solo cambia la URL guardada en `PlayerPrefs` (`api_url`): `http://IP_DEL_PC:8001`. Cambiar el valor por defecto en `VuelosApi.Start()` (`"http://127.0.0.1:8000"` → `8001`), y actualizar `GUIA_PASO_A_PASO.md` (líneas que citan 8000: arranque, URL del móvil, firewall).
- Añadir `python-multipart matplotlib seaborn` a `requirements.txt` (o crear uno para su parte).

**Opción B (si quiero una sola API): fusionar en `api.py`.**
- Copiar a `api.py` los endpoints de ellos que falten (`/quienes_somos`, `/metadata`, `/cargar_y_entrenar`, `/grafico`) y su lógica de entrenamiento de los 7 modelos.
- Resolver el choque de `/predecir`: dejar el mío como `/predecir` (lo usa Unity) y exponer el suyo como `/predecir_vuelo`, o al revés. Cualquiera de las dos obliga a tocar el otro cliente (`VuelosApi.cs` o `API_URL`/ruta en su Streamlit), y su Streamlit es de un compañero: mejor no editarlo y avisarle.
- Tener en cuenta que `/cargar_y_entrenar` cambiaría `Region_Code`/`Airline_Code` en caliente; mi `REGION_CODE`/`AIRLINE_CODE` globales deberían actualizarse a la vez o se romperá `/predecir`.

**Opcional, valor añadido para la demo**: en Unity, un botón que pida `POST /grafico` (en el backend de Xavier) y muestre `imagen_b64` con `Convert.FromBase64String` + `Texture2D.LoadImage` en un `RawImage`. Solo si hay tiempo; no es necesario para arrancar.

### Comprobaciones antes de dar nada por bueno
- Arrancar su backend y abrir `http://127.0.0.1:8000/docs`; probar `GET /metadata` (debe salir `cargado: true`).
- Arrancar `api.py` en 8001 y probar `GET /destinos`; si sale vacío, faltan códigos en `destinos.csv`.
- Comprobar que `Destination City` del CSV real coincide con los `iata` de `destinos.csv`: mi API solo se probó con un CSV sintético, **no con el MAD17.csv real**.
- Nadie ha compilado el C# de Unity ni ejecutado esto con los datos reales.

### No hacer
- No modificar los ficheros de la carpeta de Drive de los compañeros.
- No copiar al repo credenciales de Vuforia que aparecen en los PDFs del profe.
