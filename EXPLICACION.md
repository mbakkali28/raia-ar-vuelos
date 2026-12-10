# Explicación: qué es el proyecto, qué se ha hecho y cómo encaja

Documentos del proyecto: esta explicación (qué y por qué), `GUIA_PASO_A_PASO.md` (cómo montarlo y lanzarlo) y `DOCUMENTACIO.md` (qué hace cada fichero, endpoints, referencias).

## 1. La idea del proyecto

**"Mapa mundi de vuelos desde Madrid en RA":** un mapa de OpenStreetMap sobre un Image Target (Vuforia). Cada destino del dataset es un punto clicable. Al clicarlo, Unity dibuja la trayectoria Madrid → destino, pide a la API los valores típicos de ese destino y la IA dice si el billete sería **Premium o Turista**. Cada vuelo consultado se puede **registrar** y se vuelve a dibujar con su trayectoria.

Se parte de lo que ya estaba hecho en **Estrategia 1** (Drive del grupo, `Proyecto > Estrategia1_CabinClass`):

- `datasets/MAD17.csv`: 224.729 filas de vuelos con origen **Madrid** en 2017 (ciudad y región de destino, aerolínea, escalas, mes, pasajeros, tarifa base y total).
- Un **Random Forest** que predice si un billete es **Cabina Premium** (Business, First, Premium Coach) o **Discount Coach**, con umbral óptimo de Youden.
- Un panel **Streamlit** y un backend **FastAPI** de los compañeros.

Lo que aporta esta parte: coordenadas de los destinos, trayectorias, registro de vuelos y la app de Unity con RA que lo consume.

**Por qué no "Google Earth en Unity":** no se puede meter Google Earth en Unity; lo más parecido (Google Photorealistic 3D Tiles + Cesium for Unity) es tecnología no vista en clase, con clave de API con facturación y demasiado pesada para móvil. Los vuelos en directo (OpenSky, FlightRadar24) añaden límites y cuentas y no usan la IA que ya tenemos. La versión reducida cubre lo mismo (registrar vuelos y marcar trayectorias) con lo visto en clase.

**Qué se reutiliza de clase (nada nuevo en el código que se ejecuta):** `UnityWebRequest` GET/POST con JSON (Newtonsoft), tiles OSM y fórmulas Slippy Map, estructura del paquete `MapaMetro` (un prefab por punto, `OnMouseDown`, `Instantiate` por cada `[lon, lat]`), `PlayerPrefs`, Vuforia Image Target, FastAPI y Streamlit. Única adaptación: `GeoUtil.cs` usa las mismas fórmulas de OSM **sin el `Floor`** porque la resta lineal de `MapLocation()` solo vale dentro de un tile (mapa mundi a zoom 3, 64 tiles).

## 2. Cómo encaja con Estrategia 1 (dos backends)

Mi API se hizo sin conocer lo que habían subido los compañeros. Reproduce **el mismo pipeline y modelo** (mismas 8 variables, mismo split y semillas, mismo Random Forest, mismo umbral de Youden) pero solo con el RF, y añade lo que necesita Unity: coordenadas, trayectorias de círculo máximo y registro. Como las dos APIs usan `POST /predecir` con cuerpos distintos y ambas ocupaban el puerto 8000, se dejan como **dos procesos independientes** sin tocar los ficheros de los compañeros. Mi `api.py` **no importa ni usa** los ficheros de Xavier (reimplementa el mismo pipeline); estos se conservan sin modificar y solo hacen falta para enseñar su parte (gráficos, comparación de modelos). Estructura: `api/` (mi API + backend de Xavier), `streamlit/` (panel mío + Streamlit de Xavier), `datasets/` (`MAD17.csv`) y `unity/`:

| Proceso | Puerto |
|---|---|
| Backend de Xavier (`api/estrategia1_FastAPI_cabinclass.py`) | 8000 |
| Streamlit de Xavier (`streamlit/estrategia1_streamlitAPI_cabinclass.py`) | 8501 |
| Mi panel (`streamlit/panel_vuelos.py`) | 8502 |
| Mi API para Unity (`api/api.py`) | **8001** |

Unity usa por defecto `http://127.0.0.1:8001`. Diferencias que conviene saber: mis claves van en español (`destino`, `aerolinea`, `tarifa_base`...) y las suyas en inglés (`region`, `airline`, `base_fare`...); yo devuelvo 400 si la aerolínea es desconocida y ellos usan código 0 en silencio; ellos permiten reentrenar con otro CSV y yo cargo una sola vez. Tabla de endpoints de ambos en `DOCUMENTACIO.md`.

## 3. Qué se ha hecho

- **API** (`api/api.py`, `destinos.csv`, `faltan_destinos.py`) y panel (`streamlit/panel_vuelos.py`): endpoints para Unity y un panel Streamlit propio. Si el cliente no envía pasajeros, cuota o escalas, se usan los valores típicos del destino (con los defectos fijos, NYC a tarifa 250 salía PREMIUM por sesgo, no por el modelo).
- **Cobertura de destinos:** el MAD17 tiene 2016 códigos de destino (de aeropuerto, no solo de ciudad). `destinos.csv` tiene ahora **292 destinos (97,59 % de los pasajeros)**; 1724 códigos poco frecuentes siguen sin coordenadas y la API los ignora. Se arregla añadiendo una línea `iata,lat,lon`. Origen de las coordenadas en `DOCUMENTACIO.md`, sección Referencias.
- **Unity** (`unity/`, Unity 6000.6, plantilla Universal 3D): scripts, tiles, JsonNet, TMP, y el script de editor `CrearEscenaVuelos.cs` (menú **RAIA > Crear escena vuelos** y **Crear escena vuelos AR**) que monta prefabs, escena, UI y referencias. Escenas `Vuelos` (sin RA, para probar) y `VuelosAR`. `activeInputHandler` en "Both" porque la plantilla Unity 6 solo trae el Input System nuevo y `OnMouseDown` necesita el antiguo.
- **Revisión del C#** por robustez: `TryParse` en la tarifa, protección con desplegable vacío, error de trayectoria visible en la UI, recarga de destinos al cambiar la URL, y el texto de información se compone en un único sitio (`ActualitzarInfo`) porque la respuesta del detalle pisaba el texto de la trayectoria con la API real (más lenta que el CSV sintético).
- **Vuforia** (según el PDF *First AR App*): paquete 11.4.4 copiado a `Packages/` y añadido a `manifest.json`; escena `VuelosAR` con ARCamera, ImageTarget (`RAIA_target.png`, generada por mí) y `MapaRoot` hijo del target (rotación X = 90, escala 1/8). Build Settings: `VuelosAR` primero, `Vuelos` segunda.

## 4. Qué tienes que hacer tú

1. Abrir `unity/` en Unity (Unity Hub: Add > project from disk, ruta `unity/`) y comprobar a mano que la escena se ve bien (UI, esferas, clic con ratón).
2. **Vuforia:** aceptar el *Developer Agreement*; pegar la licencia en ARCamera → *Open Vuforia Engine configuration* → *Add license* (no en ningún fichero); probar con la cámara enseñando `RAIA_target.png` y ajustar escala/rotación de `MapaRoot` si hace falta.
3. Build Android si se pide (*Allow downloads over HTTP*, ya activado por el script; URL `http://IP_DEL_PC:8001`).
4. Decidir qué se entrega (por ejemplo, el `.tgz` de Vuforia pesa 138 MB y `MAD17.csv` es de vuestro Drive) y revisar la sección Referencias de `DOCUMENTACIO.md`.
5. Confirmar con la profe que Estrategia 1 (Random Forest) cuenta como modelo de IA y si se entrega el script de editor `CrearEscenaVuelos.cs`, que no se vio en clase.

## 5. Qué NO se ha probado (honesto)

Hecho con el `MAD17.csv` real:
- Backend de los compañeros en 8000: `/metadata` con `cargado: true` (224.729 filas, AUC 0,911, umbral 0,3051).
- Mi API en 8001: `/destinos` devuelve 292 destinos y todos los endpoints responden bien. Los dos servidores corren a la vez.
- Antes de la última ampliación de destinos (225 destinos), el panel Streamlit (`AppTest`) y los tests de PlayMode de Unity pasaron con la API real (clic en NEW YORK → 5768 km y 40 puntos; 1800 → PREMIUM, 250 → TURISTA; API apagada sin excepción; escena `VuelosAR` con 64 tiles).

**No probado:**
- **Tests de PlayMode de Unity en esta última sesión:** no se ejecutaron (el editor tenía el proyecto abierto) y el C# no se compiló de nuevo. Los últimos resultados de PlayMode son los de 225 destinos.
- **Últimos 67 destinos de `destinos.csv`** (de `BLL` a `CUC`): coordenadas aproximadas del centro de ciudad escritas de memoria, **sin contrastar con GeoNames**. Los 149 anteriores sí salen de GeoNames.
- Render con cámara (las pruebas fueron con `-nographics`), clics reales con ratón o táctil, detección de Vuforia con cámara real (falta licencia), build Android y móvil.

## 6. Qué no es de clase (auditoría)

- **Código que se ejecuta:** nada nuevo. `requirements.txt` solo suma `python-multipart`, `matplotlib` y `seaborn` por el backend de los compañeros. Lo no dado en clase está citado en `DOCUMENTACIO.md` (Referencias): fórmula del círculo máximo, Slippy Map sin `Floor`, `FindFirstObjectByType` (Unity 6) y coordenadas de GeoNames.
- **Herramientas auxiliares mías:** `CrearEscenaVuelos.cs` (API de editor; si no se entrega, la escena se monta a mano con la Parte B de la guía), tests de PlayMode, `AppTest`, Pillow y `curl`, y `faltan_destinos.py`.
- **Credenciales:** el PDF *First AR App* incluye un usuario y contraseña del portal Vuforia. No se han copiado a ningún fichero.
