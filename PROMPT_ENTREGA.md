# Prompt para el agente de código

Copia todo lo que hay debajo de la línea en tu agente (Claude Code, Cursor...) con esta carpeta abierta.

---

Eres mi ayudante para un proyecto de la asignatura RAIA (UPC). Tienes que montar y probar un proyecto de **RA + IA con Python, Streamlit y Unity**. Lee primero `00_PROPUESTA.md`, `CODIGOS_PROFE.md`, `GUIA_PASO_A_PASO.md` y `REFERENCIAS.md`: ahí está el contexto y lo que se ha dado en clase.

## Reglas

1. **Usa solo lo que se ha dado en clase**: `UnityWebRequest` GET y POST con JSON y Newtonsoft (`JObject`, `JArray`, `UploadHandlerRaw`), `PlayerPrefs`, `OnMouseDown`, fórmulas Slippy Map de OSM, prefabs con `Instantiate` y `MapLocation()` como en `MapaMetro`, `RoutePointScript`, `Input.location`, Vuforia Image Target, UI con Canvas y TextMeshPro, FastAPI y Streamlit. **No añadas librerías ni paquetes nuevos** (nada de Cesium, Google Earth, AR Foundation ni OpenSky). Si crees que hace falta algo nuevo, pregúntamelo antes.
2. Los **comentarios del código C# en catalán**, con el estilo de los ejemplos de clase.
3. Todo lo que no puedas probar (Unity, Vuforia, móvil) lo dices claramente. No me digas que funciona si solo has leído el código.
4. **Cita todo lo que no venga de la profe**: si usas código, fórmulas o datos de fuera (repo, web, documentación), añádelo a `REFERENCIAS.md` con su enlace. Las coordenadas que añadas, contrástalas con GeoNames (`cities15000`).

## Qué hay ya hecho (revísalo y úsalo, no lo rehagas)

- `api/api.py`: FastAPI con el Random Forest de Estrategia 1 sobre `MAD17.csv`. Endpoints `/estat`, `/destinos`, `/destinos/{iata}`, `/trayectoria/{iata}`, `/predecir`, `/registrar`, `/historial`.
- `api/destinos.csv`: lat/lon por código IATA de ciudad.
- `api/panel_vuelos.py`: panel Streamlit que usa la API.
- `unity/Scripts/*.cs`: `GeoUtil`, `MapaMundoScript`, `RoutePointScript`, `DestinoScript`, `VuelosApi`.
- `unity/Resources/TilesMundo/3/`: 64 tiles de OSM a zoom 3.

## Qué tienes que hacer

1. **API**: crea un entorno virtual, instala `api/requirements.txt` y arranca `api.py` con el `MAD17.csv` real. Comprueba todos los endpoints con `curl` o `/docs`. Mira qué códigos de `Destination City` del MAD17 **no** están en `destinos.csv` (los más frecuentes por pasajeros) y añade sus coordenadas. Enséñame la lista de lo que añades.
2. **Unity**: si puedes ejecutar Unity en línea de comandos, crea el proyecto (Universal 3D, 6000.x), importa `JsonNet.9.0.1.unitypackage`, copia scripts y `Resources`, y escribe un **script de editor** (`Assets/Editor/CrearEscenaVuelos.cs`, menú "RAIA > Crear escena vuelos") que cree por código los prefabs `Destino` y `PuntoRuta`, `MapaRoot`, `Gestor`, el Canvas con la UI y todas las referencias de `VuelosApi`, tal como indica la Parte B de la guía. Si no puedes ejecutar Unity, deja el script escrito y avísame de que no está probado.
3. **RA**: deja el montaje con Vuforia (Parte C) como guía de pasos, porque la licencia y el SDK los tengo que poner yo. No escribas ni copies ninguna licencia ni contraseña en ningún fichero.
4. **Revisión del código C#**: léelo con ojo de compilador (tipos, `using`, nombres de campos) y corrige lo que encuentres. `FindFirstObjectByType` es de Unity 6.
5. Crea `DOCUMENTACIO.md` (solo para entenderlo yo, no se entrega) con: qué hace cada script, el flujo de una petición Unity → API → Unity y las pruebas que has hecho.

## Pruebas que quiero ver (con el resultado real)

- `/predecir` con tarifa alta (1800) y baja (250) para un mismo destino. Debe salir Premium y Turista, respectivamente.
- `/trayectoria/NYC` devuelve el primer punto en Madrid (lon -3.70, lat 40.42) y el último en Nueva York.
- `/registrar` dos veces y `/historial` devuelve 2 elementos.
- En Unity (si puedes): Madrid cae en la península ibérica, un clic en un destino dibuja la trayectoria, **Predecir** muestra una clase, y con la API apagada se ve el mensaje de error y no una excepción.

## Entrega final

Una lista corta con: qué has cambiado, qué has probado de verdad, qué **no** has podido probar y qué tengo que hacer yo a mano (licencia de Vuforia, Image Target, build del móvil).
