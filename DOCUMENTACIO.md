# DOCUMENTACIO (solo para entenderlo, no se entrega)

## Qué hace cada script

| Fichero | Qué hace |
|---|---|
| `api/api.py` | Carga `MAD17.csv`, entrena el Random Forest (Estrategia 1) al arrancar y expone los endpoints. Convierte la ciudad en lat/lon con `destinos.csv` y calcula el arco Madrid→destino (círculo máximo). |
| `api/destinos.csv` | `iata,lat,lon` de 79 ciudades + MAD. |
| `api/panel_vuelos.py` | Panel Streamlit que consume la API (mapa, predicción, registro). |
| `api/faltan_destinos.py` | Lista los códigos del MAD17 sin coordenadas, ordenados por pasajeros. |
| `unity/Scripts/GeoUtil.cs` | Slippy Map sin `Floor`: lat/lon → posición local en el mapa de 8×8 tiles. |
| `unity/Scripts/MapaMundoScript.cs` | Instancia los 64 tiles (prefab `TileMap`) con su textura de `Resources`. |
| `unity/Scripts/DestinoScript.cs` | Prefab clicable de cada ciudad. `OnMouseDown` avisa a `VuelosApi`. |
| `unity/Scripts/RoutePointScript.cs` | Prefab de cada punto de la trayectoria. |
| `unity/Scripts/VuelosApi.cs` | Cliente HTTP: carga destinos, detalle, trayectoria, predice, registra y pinta el historial. Guarda URL y último destino en `PlayerPrefs`. |
| `unity/Editor/CrearEscenaVuelos.cs` | Menú `RAIA > Crear escena vuelos`: crea prefabs, escena, UI y referencias. |
| `unity-proyecto/Assets/Tests/PlayMode/VuelosPlayTests.cs` | Tests que arrancan la escena y la prueban contra la API. |

## Flujo de una petición (clic en NYC)

1. Clic → `DestinoScript.OnMouseDown` → `VuelosApi.SeleccionarDestino("NYC")`.
2. `GET /destinos/NYC` → JSON con aerolíneas y valores típicos → se rellenan desplegable y tarifa.
3. `GET /trayectoria/NYC?puntos=40` → `coordinates` `[[lon,lat],...]` → un `PuntoRuta` por punto, colocado con `GeoUtil`.
4. Botón Predecir → `POST /predecir` (JSON con Newtonsoft + `UploadHandlerRaw`) → `{prob_premium, umbral, clase}` → la UI muestra PREMIUM o TURISTA.
5. Registrar → `POST /registrar` guarda en `registro.json`; Ver historial → `GET /historial` y dibuja cada trayectoria (amarillo = premium, azul = turista).

## Pruebas realizadas (resultado real)

**Con el MAD17 REAL (224.729 filas, 2016 destinos; la API arranca con umbral Youden 0,305):**
- Primera pasada: con la tarifa 250 salía **PREMIUM** (0,49) para NYC. Causa: los defectos de la API (`pasajeros=20`, `cuota_aerolinea=30`, 0 escalas) no son típicos del destino. Arreglo: si no se envían, se usan los valores típicos del destino (mediana/moda, los mismos de `/destinos/{iata}`). Resultado: 1800 → PREMIUM (0,925), 250 → DISCOUNT_COACH (0,143). Con los valores típicos que manda Unity también salen LON, MIA y BUE correctos (250 Turista, 1800 Premium).
- `/trayectoria/NYC` (Madrid → Nueva York, 5768 km), `/registrar` ×2 y `/historial` (2 elementos): correctos.
- `destinos.csv` cubría el 63 % de los pasajeros; con 149 añadidos, el 95.9 %. Panel Streamlit probado con `AppTest` (225 destinos, Predecir, Registrar, sin excepciones).
- Unity PlayMode con la API real: 225 destinos, clic en NEW YORK → 5768 km y 40 puntos, 1800 → PREMIUM 92,7 %, 250 → TURISTA 14,9 %, API apagada → mensaje sin excepción. Bug encontrado y corregido: el texto de km lo pisaba la respuesta de `/destinos/{iata}` (carrera entre corrutinas).

**Primera pasada con CSV sintético** (30.000 filas, no el MAD17 real):
- `/predecir` NYC, IB, tarifa 1800 → `PREMIUM`, prob 0.9451; tarifa 250 → `DISCOUNT_COACH`, prob 0.0251.
- `/trayectoria/NYC` → 40 puntos, 5768 km, primero `[-3.7038, 40.4168]` (Madrid), último `[-74.006, 40.7128]` (Nueva York).
- `/registrar` ×2 → ids 1 y 2; `/historial` → 2 elementos.
- Errores: destino inexistente → 404; destino sin coordenadas → 404; aerolínea desconocida → 400.

**Unity 6000.6.11f1 en headless** (`-runTests -testPlatform PlayMode`): 2 tests, 2 pasan.
- 78 destinos cargados, 64 tiles con textura.
- Clic en NYC → trayectoria de 40 puntos; Madrid en local (0.42, 0.48) y NYC en (-1.14, 0.49).
- Predecir tarifa 1800 → `PREMIUM P(premium)=98.6 %`; 250 → `TURISTA 0.6 %`.
- API apagada → `Error API: Cannot connect to destination host` y sin excepción.
- Comprobación visual de las posiciones: mosaico de los 64 tiles con los puntos calculados con la misma fórmula (Madrid sobre España, NYC en la costa este).

## Vuforia
Escena `VuelosAR` (paquete Vuforia 11.4.4 de la profe): ARCamera + ImageTarget (`RAIA_target.png`) con `MapaRoot` de hijo (rot X 90, escala 1/8). Test de PlayMode: pasa (estructura, 64 tiles, 225 destinos). Falta licencia, aceptar el Developer Agreement y probar con cámara.

## Lo que NO está probado
render con cámara (se corrió `-nographics`), clics reales con ratón/táctil, detección de Vuforia con cámara real (falta licencia), build Android, móvil.
