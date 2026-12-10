# Proyecto RAIA: vuelos en RA (propuesta y viabilidad)

## 1. Qué tenemos ya (Estrategia 1)

En el Drive del grupo (`Proyecto > Estrategia1_CabinClass`) ya está hecho:

- Dataset `MAD17.csv`: 224.729 filas de vuelos con origen **Madrid** en 2017. Trae ciudad y región de destino, aerolínea, escalas, mes, pasajeros, tarifa base y tarifa total.
- Un **Random Forest** que predice si un billete es **Cabina Premium** (Business, First, Premium Coach) o **Discount Coach**, con umbral óptimo de Youden.
- Un panel **Streamlit** (`codigo_estrategia1_streamlit.txt`) que entrena 7 modelos y deja probar vuelos.

Lo que falta para cumplir el enunciado del proyecto (Python + IA, Streamlit, Unity con RA): una **API FastAPI** y la parte de **Unity en RA** que la llame.

## 2. Veredicto sobre la idea de "Google Earth en Unity"

**Tal cual, no es viable para esta asignatura.** Motivos:

- Google Earth no se puede meter en Unity. Lo más parecido es Google Photorealistic 3D Tiles con el paquete Cesium for Unity. Es tecnología nueva que no hemos visto en clase, necesita clave de API con facturación, es muy pesada para un móvil y no tiene sentido en RA.
- Datos de vuelos **en directo** (OpenSky, FlightRadar24) añaden límites de peticiones, registro y cuentas. Además no tienen nada que ver con la IA que ya tenemos.

**La idea sí es viable en versión reducida**, con lo que ya hemos dado en clase y con lo que ya tenemos hecho:

> **"Mapa mundi de vuelos desde Madrid en RA"**: un mapa de OpenStreetMap sobre un Image Target. Cada destino del dataset es un punto clicable. Al clicarlo, Unity dibuja la trayectoria Madrid → destino, pide a la API los valores típicos de ese destino y la IA dice si el billete sería **Premium o Turista**. Cada vuelo consultado se puede **registrar** y se vuelve a dibujar con su trayectoria.

Esto cubre lo que quería el compañero ("registre los vuelos y marque las trayectorias") sin Google Earth.

## 3. Qué reutilizamos de clase (nada nuevo)

| Pieza de clase | Para qué la usamos |
|---|---|
| `UnityWebRequest.Get` y `Post` con JSON (Newtonsoft, `JObject`, `JArray`, `UploadHandlerRaw`) | Hablar con la API FastAPI (`GetRequest.cs`, `PostRequest.cs`, `FastApiDemo.cs`) |
| OSM tiles + fórmulas Slippy Map | Mapa mundi (zoom 3, 64 tiles) |
| `MapaMetro.unitypackage` (`MapHandlerS`, `TileMap.prefab`, `StopMetroScript`, `OpenDataScript`) | Misma estructura: un prefab por punto, colocado con `MapLocation()` |
| `OnMouseDown` | Clicar un destino |
| `RoutePointScript` + `Instantiate` por cada `[lon, lat]` (OpenRouteService) | Dibujar la trayectoria. La API devuelve `coordinates` con el mismo formato que ORS |
| `PlayerPrefs` | Guardar la URL de la API y el último destino |
| `Input.location` (GPS) | Opcional: mostrar al usuario y la distancia a Madrid (`UserS.cs` del paquete) |
| Vuforia Image Target + UI (Canvas, TMP, botones) | La parte de RA y los controles |
| FastAPI + Streamlit (entrega anterior) | API y panel |

**Única adaptación respecto a clase:** `MapLocation()` del paquete calcula la latitud con una resta lineal dentro de un solo tile. Eso vale para Barcelona a zoom 16 pero falla en un mapa mundi. Se cambia por las mismas fórmulas de OSM **sin el `Floor`** (`GeoUtil.cs`).

## 4. Arquitectura

```
MAD17.csv ──► api.py (FastAPI + Random Forest Estrategia 1) ◄──── Streamlit (panel_vuelos.py)
                  ▲
                  │ HTTP + JSON
                  ▼
        Unity (Vuforia Image Target + mapa OSM + prefabs)
```

Endpoints de la API:

| Método | Ruta | Devuelve |
|---|---|---|
| GET | `/estat` | Comprobación de que el servidor está vivo |
| GET | `/destinos` | Lista de ciudades con lat/lon, pasajeros y % premium |
| GET | `/destinos/{iata}` | Valores típicos (tarifa, tasas, aerolíneas) para precargar el formulario |
| GET | `/trayectoria/{iata}` | Puntos `[lon, lat]` del arco Madrid → destino |
| POST | `/predecir` | `prob_premium` y `clase` |
| POST | `/registrar` | Lo mismo y lo guarda en `registro.json` |
| GET | `/historial` | Vuelos registrados |

## 5. Alcance sugerido

**Mínimo (lo que cumple el enunciado):** API + Streamlit + Unity con mapa, puntos, clic, trayectoria y predicción.

**Extras si sobra tiempo:**
1. Registrar y ver historial en Unity (ya está hecho en el código).
2. GPS del usuario y distancia a Madrid (`UserS.cs` y `CalcDistance` del paquete).
3. Un segundo origen o filtrar por mes con un slider.
4. Vuelos en directo con OpenSky. **No lo recomiendo**: añade límites y cuentas y no usa la IA.

## 6. Puntos a confirmar con el profesor

1. **Vuforia.** Confirmado: el material de clase (`FirstARAppStepsToFollowDetailed.pdf` y el paquete `add-vuforia-package-11-4-4`) usa Vuforia con Image Target. Esta propuesta usa Vuforia; ya está montada la escena `VuelosAR` (ver `EXPLICACION.md`, sección 8). Quedan la licencia y la prueba con cámara. Si el enunciado exigiera AR Foundation, habría que cambiar el Image Target por `AR Tracked Image Manager`.
2. **Que Estrategia 1 cuente como el "modelo de IA"** del apartado 1 del enunciado. Debería, porque está entrenado y se integra en la API.

## 7. Limitaciones (honestas)

- Las coordenadas de `destinos.csv` son del centro de cada ciudad para 79 códigos IATA de ciudad, contrastadas con GeoNames (ver `REFERENCIAS.md`). Si en el dataset aparece un destino que no está en esa lista, la API lo ignora. Se arregla añadiendo una línea.
- `MAD17.csv` es de 2017 y agregado por mes: **no son vuelos individuales ni trayectorias reales**. La trayectoria es el arco de círculo máximo Madrid → destino.
- La API, el panel y la escena de Unity se han probado con el `MAD17.csv` real (ver `EXPLICACION.md`, sección 6) y con Unity 6000.6 en modo headless (PlayMode). **No** se han probado en un móvil ni con la licencia de Vuforia. `destinos.csv` cubre ~96 % de los pasajeros; el resto de destinos (1791 códigos poco frecuentes) la API los ignora.
- Los tiles son de OpenStreetMap. Hay que mantener la atribución "© OpenStreetMap contributors" (un `TMP_Text` en una esquina).

## 8. Ficheros de esta carpeta

| Fichero | Contenido |
|---|---|
| `00_PROPUESTA.md` | Este documento |
| `CODIGOS_PROFE.md` | Código y pasos de clase que reutilizamos, copiados tal cual |
| `GUIA_PASO_A_PASO.md` | Cómo montarlo todo desde cero (Python, Unity, RA) |
| `PROMPT_ENTREGA.md` | Prompt para que un agente de código lo monte y lo pruebe |
| `api/` | `api.py`, `destinos.csv`, `panel_vuelos.py`, `requirements.txt` |
| `unity/Scripts/` | `GeoUtil.cs`, `MapaMundoScript.cs`, `RoutePointScript.cs`, `DestinoScript.cs`, `VuelosApi.cs` |
| `unity/Resources/TilesMundo/3/` | 64 tiles de OSM del mundo a zoom 3, ya descargados |
