# Explicación: qué se ha hecho, por qué y cómo

Todo parte de `PROMPT_ENTREGA.md`, y se ha seguido su lista y sus reglas (solo lo dado en clase, comentarios C# en catalán, citar fuentes, decir lo que no se ha probado). He tenido en cuenta lo de `RAIA/streamlit/unity` (paquetes `JsonNet` y `MapaMetro`, proyecto `XatIA`) para usar la misma estructura que en clase.

## Cómo iniciar el proyecto (ya está todo montado)

Todo está en `raia-ar-vuelos/`. `MAD17.csv` ya está en esa carpeta y la API lo encuentra sola.

**1. API (terminal 1)**
```
cd raia-ar-vuelos/api
python -m venv venv
source venv/bin/activate            # Windows: venv\Scripts\activate
pip install -r requirements.txt
uvicorn api:app --host 0.0.0.0 --port 8000
```
Tarda unos segundos en entrenar el Random Forest. Comprueba `http://127.0.0.1:8000/estat` (debe salir `"estat":"ok"`) o `http://127.0.0.1:8000/docs`.

**2. Panel Streamlit (terminal 2, opcional)**
```
cd raia-ar-vuelos/api
source venv/bin/activate
streamlit run panel_vuelos.py
```

**3. Unity**
1. Unity Hub → *Add* → carpeta `raia-ar-vuelos/unity-proyecto` → abrir con Unity 6000.x. La primera vez reimporta todo y tarda unos minutos.
2. Con la API en marcha, abre una de las dos escenas y pulsa **Play**:
   - `Assets/Scenes/Vuelos.unity`: mapa en pantalla, sin RA. Sirve para probar la parte de la API y la IA: clic en un destino → trayectoria; **Predecir** → PREMIUM o TURISTA; **Registrar** y **Ver historial**.
   - `Assets/Scenes/VuelosAR.unity`: lo mismo con Vuforia (lo que pide la profe). Necesita antes la licencia (ver abajo).
3. Si las escenas hubieran desaparecido o se quieren regenerar: menú **RAIA > Crear escena vuelos** y **RAIA > Crear escena vuelos AR**.

**4. Móvil (Android):** el móvil y el PC en la misma wifi, puerto 8000 abierto en el firewall, y en el campo "URL API" de la app escribir `http://IP_DEL_PC:8000`. Con `127.0.0.1` el móvil se buscaría a sí mismo.

## Lo que tienes que hacer tú

1. **Abrir `unity-proyecto` en Unity** y comprobar a mano que la escena se ve bien (UI, esferas de los destinos, clic con el ratón). Yo solo lo probé sin pantalla.
2. **Vuforia:**
   - Aceptar el *Vuforia Developer Agreement* cuando Vuforia lo pida al hacer Play.
   - Entrar en el portal de Vuforia, copiar una licencia y pegarla: ARCamera → *Open Vuforia Engine configuration* → *Add license*. No la pongas en ningún fichero.
   - Probar con la cámara enseñando `RAIA_target.png` (en pantalla o impresa): debe salir el mapa encima. Si sale muy grande, pequeño o girado, ajusta la escala o rotación de `MapaRoot` (rot X 90, escala 1/8).
3. **Build para el móvil** (si se pide): Android, con *Allow downloads over HTTP* (ya activado por el script), y la URL de la API como arriba.
4. **Entrega:** decidir qué se entrega (por ejemplo, no hace falta `Packages/com.ptc.vuforia.engine-11.4.4.tgz`, 138 MB, ni el `MAD17.csv`) y repasar `REFERENCIAS.md`, que es donde se cita todo lo que no viene de la profe. `EXPLICACION.md` y `DOCUMENTACIO.md` son solo para ti.
5. **Dudas a confirmar con la profe:** que Estrategia 1 (Random Forest) cuente como el modelo de IA, y si quiere que se entregue el script de editor `CrearEscenaVuelos.cs`, que no se vio en clase.

## 1. API (paso 1 del prompt)

> Esta sección es la primera pasada, con datos sintéticos. Se repitió con el MAD17 real: ver sección 6.

**Qué:** entorno virtual (en `/tmp`, fuera de la entrega), `pip install -r requirements.txt`, API arrancada y todos los endpoints probados con `curl`.

**Problema:** el `MAD17.csv` real **no está en el equipo** (solo en vuestro Drive). Para poder probar generé un CSV sintético con la misma cabecera, coma decimal incluida (mi primer intento usaba punto y la API falló; lo corregí). Los resultados valen para comprobar la API, **no** para juzgar el modelo.

**Consecuencia:** no se puede saber qué códigos del MAD17 faltan en `destinos.csv`, ni por tanto añadir coordenadas. En su lugar dejé `api/faltan_destinos.py`: con el MAD17 real, `python faltan_destinos.py ruta/MAD17.csv` saca la lista ordenada por pasajeros. Las coordenadas nuevas hay que contrastarlas con GeoNames `cities15000` (regla 4).

**Resultados:** las pruebas pedidas salen bien (detalle en `DOCUMENTACIO.md`): 1800 → PREMIUM, 250 → Discount Coach; trayectoria NYC de Madrid a Nueva York; 2 registros → historial de 2.

## 2. Unity (paso 2)

**Qué:** existe Unity 6000.6.11f1 y funciona en línea de comandos, así que sí se ha podido hacer:
- Proyecto `unity-proyecto/` a partir de la plantilla Universal 3D (URP) de la propia instalación.
- Importado `JsonNet.9.0.1.unitypackage` y TMP Essentials (`-importPackage`), scripts y `Resources/TilesMundo`.
- `Assets/Editor/CrearEscenaVuelos.cs` (copia en `unity/Editor/`): menú **RAIA > Crear escena vuelos**. Crea los prefabs `TileMap`, `Destino` y `PuntoRuta`, `MapaRoot`, `Gestor`, el Canvas (info, resultado, dropdown, tarifa, slider de mes, 3 botones, URL API, atribución OSM), los `OnClick` y todas las referencias de `VuelosApi`, y pone Android en "Allow downloads over HTTP". Lo ejecuté en headless y generó `Assets/Scenes/Vuelos.unity`.
- Cambié `activeInputHandler` a "Both" en `ProjectSettings`: la plantilla Unity 6 solo trae el Input System nuevo y `OnMouseDown` y el `StandaloneInputModule` necesitan el antiguo. Sin esto, los clics no funcionarían.

**Cómo lo probé:** tests de PlayMode (`unity-proyecto/Assets/Tests/PlayMode`) que cargan la escena y ejercen el flujo real (clic simulado con `OnMouseDown`, `Predir`, API apagada). 2/2 pasan.

## 3. Revisión del C# (paso 4)

Los scripts compilaron sin errores en Unity 6. Cambios que hice por robustez, en `VuelosApi.cs`:
- `float.Parse` de la tarifa → `TryParse` con mensaje "Tarifa no valida" (antes lanzaba excepción con el campo vacío).
- Protección si el desplegable de aerolíneas está vacío.
- `SendMessage("MapLocation")` → llamada directa a `RoutePointScript.MapLocation()`.
- Error al pedir la trayectoria: ahora también se muestra en la UI (antes solo `Debug.LogError`).
- Al cambiar la URL de la API se borran los destinos y se recargan (antes seguían los antiguos o se duplicaban).
- La UI muestra **PREMIUM** o **TURISTA** (la API devuelve `DISCOUNT_COACH`).

Las fórmulas de `GeoUtil` las comprobé a mano y con un mosaico de los 64 tiles con los puntos encima: Madrid sobre España y Nueva York en la costa este.

## 4. Vuforia (paso 3, primera pasada; lo definitivo está en la sección 8)

No se ha tocado: la licencia y el SDK los pones tú. La Parte C de `GUIA_PASO_A_PASO.md` es la guía; no se escribió ninguna licencia en ningún fichero.

## 5. Documentación y referencias

`DOCUMENTACIO.md` (scripts, flujo, pruebas), esta explicación, y `REFERENCIAS.md` ampliado con lo nuevo (script de editor, tests, `faltan_destinos.py`). `GUIA_PASO_A_PASO.md` tiene un apartado B0 para el atajo del proyecto montado.

(Lo que queda por hacer está al principio: «Lo que tienes que hacer tú».)

## 6. Segunda pasada: con el MAD17 real (`MAD17.csv` ya estaba en la carpeta)

1. **Cobertura de destinos.** El MAD17 real tiene 2016 códigos de destino (de aeropuerto, no solo de ciudad: `TCI` = Tenerife) y `destinos.csv` solo cubría el 63 % de los pasajeros. Añadí los 149 siguientes por pasajeros con coordenadas de GeoNames `cities15000` (descargado aparte). Lista y casos manuales en `DESTINOS_ANADIDOS.md`. Cobertura nueva: 95.9 %. Billund no está en `cities15000` y se omitió.
2. **Fallo de la predicción.** Con los datos reales, `/predecir` con tarifa 250 daba PREMIUM. No era el modelo: el valor por defecto fijo (20 pasajeros, cuota 30, 0 escalas) no es normal para NYC y sesgaba el resultado. Ahora, si el cliente no envía pasajeros/cuota/escalas, se usan los típicos del destino. Unity y Streamlit ya los enviaban, así que su comportamiento no cambia.
3. **Bug en Unity.** Con la API real (más lenta) el texto "NEW YORK - 5768 km" se perdía: la respuesta del detalle pisaba el texto que había puesto la trayectoria. Ahora el texto se compone en un único sitio (`ActualitzarInfo`). Con el CSV sintético no se veía por ser más rápido: por eso conviene probar con datos reales.
4. **Resultado:** API, panel Streamlit y los 2 tests de PlayMode pasan con el MAD17 real. Sigue sin probar: la vista real con ratón/móvil y Vuforia.

## 7. ¿Se ha usado algo que no se dio en clase? (auditoría)

**Código que se entrega y se ejecuta (Python y C# de Unity): nada nuevo.** `requirements.txt` no cambió (fastapi, uvicorn, pandas, numpy, scikit-learn, streamlit, requests). El C# en ejecución usa solo `UnityWebRequest` GET/POST, Newtonsoft, `PlayerPrefs`, `OnMouseDown`, `Instantiate`, TMP y UI. Lo único que no es de la profe está citado en `REFERENCIAS.md`: la fórmula del círculo máximo, el Slippy Map sin `Floor`, `FindFirstObjectByType` (Unity 6) y las coordenadas de GeoNames.

**Herramientas auxiliares que usé yo y que NO forman parte de lo que se entrega como funcionalidad:**
- `unity/Editor/CrearEscenaVuelos.cs`: script de editor (API de editor, `TMP_DefaultControls`, `UnityEventTools`, y para Vuforia `EditorApplication.ExecuteMenuItem` y `SerializedObject`). No se vio en clase; es una comodidad para montar la escena. Si preferís no entregarlo, la escena se monta a mano con la Parte B de la guía.
- Tests de PlayMode (`Assets/Tests/PlayMode`, Unity Test Framework): solo para mis pruebas.
- `streamlit.testing` (`AppTest`), Pillow (mosaico de comprobación) y `curl`: solo para probar, no están en el proyecto.
- Plantilla Universal 3D (URP) y ajuste de Input a "Both" (para que `OnMouseDown` funcione en Unity 6).
- `faltan_destinos.py`: pandas como en clase, pero es un script nuevo.

**Vuforia:** en la primera pasada dije que no lo encontraba porque mi búsqueda se cortó y no llegó a `RAIA/streamlit/unity`. Allí sí están el PDF `FirstARAppStepsToFollowDetailed.pdf` y, en `~/Downloads`, `add-vuforia-package-11-4-4.unitypackage` (el sha256 coincide con su `.sha256`). **La profe usa Vuforia**; ver la sección 8.

El PDF *First AR App* incluye un usuario y una contraseña del portal Vuforia. **No los he copiado a ningún fichero** (regla del prompt). La licencia hay que pegarla a mano.

## 8. Vuforia (lo que pide la profe)

Se ha seguido `FirstARAppStepsToFollowDetailed.pdf` (Universal 3D → importar paquete Vuforia → quitar Main Camera → ARCamera + ImageTarget en (0,0,0) → hijo del target → licencia → Play).

**Qué se ha hecho**
1. **Paquete.** `add-vuforia-package-11-4-4.unitypackage` contiene un `.tgz` (`com.ptc.vuforia.engine` 11.4.4) y un script que lo añade al proyecto. Ese script no actúa en modo batch, así que hice lo mismo a mano: copié el `.tgz` a `unity-proyecto/Packages/` y añadí `"com.ptc.vuforia.engine": "file:com.ptc.vuforia.engine-11.4.4.tgz"` a `Packages/manifest.json`. Compila sin errores. (Pesa ~138 MB; si no se quiere en la entrega, se vuelve a importar el paquete desde Unity.)
2. **Escena `Assets/Scenes/VuelosAR.unity`**, creada con **RAIA > Crear escena vuelos AR**. El script ejecuta los mismos menús que el PDF (`GameObject > Vuforia Engine > AR Camera` e `Image Target`), quita la Main Camera, deja el ImageTarget en (0,0,0) y hace `MapaRoot` hijo suyo con **rotación X = 90** y **escala 1/8** (8 tiles = 8 unidades; target de ancho 1).
3. **Imagen del target.** El PDF usa un `LogoUPC` que no está en el equipo. Generé `RAIA_target.png` (1024×1024, formas, líneas y el texto "RAIA VUELOS", muchas esquinas para que Vuforia la detecte bien); está en `Assets/Targets/` y copiada en la carpeta raíz para imprimirla o ponerla en otra pantalla. El Image Target es de tipo imagen a partir de textura (el tipo por defecto del menú, el mismo que el "arrastrar la imagen al ImageTarget" del PDF) y la textura se importó legible y sin compresión.
4. **Build Settings:** `VuelosAR` primero, `Vuelos` (sin AR, para probar en el ordenador) segunda.

**Cómo se probó:** PlayMode (3 tests, pasan con la API real): `VuelosAR` carga, `MapaRoot` es hijo de `ImageTarget`, no queda Main Camera, los tiles miran hacia arriba sobre el target, hay 64 tiles y 225 destinos cargados.

**Lo que NO se ha podido probar y tienes que hacer tú**
- Vuforia, al arrancar, dice: *"The Vuforia Developer Agreement needs to be accepted before using Vuforia in an application."* → aceptarlo en la configuración de Vuforia en el Editor.
- **Licencia:** ARCamera → *Open Vuforia Engine configuration* → *Add license* → pegar la clave (campo `License Key`). No está en ningún fichero.
- **Detección real** de la imagen con la cámara del ordenador y del móvil, y el aspecto del mapa sobre el target (tamaño, orientación): no se puede comprobar sin licencia ni cámara.
- Build Android (permiso de cámara, mismo wifi, `http://IP_DEL_PC:8000`).
