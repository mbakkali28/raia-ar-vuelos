# -*- coding: utf-8 -*-
# Panel Streamlit unico del proyecto: habla SOLO con la API (api/api.py, puerto 8001); no entrena nada.
# Los vuelos que Unity registra por /registrar aparecen en "Vuelos registrados" (se refresca solo).
# Arranque (desde streamlit/):  streamlit run panel_vuelos.py      (puerto por defecto 8501: es el unico panel)
#   o bien:  cd streamlit && streamlit run panel_vuelos.py --server.port 8501
import base64
import time

import pandas as pd
import requests
import streamlit as st

st.set_page_config(page_title="RAIA - Vuelos RA", page_icon="✈️", layout="wide")

API = st.sidebar.text_input("URL de la API", "http://127.0.0.1:8001").rstrip("/")
PAGINA = st.sidebar.radio("Navegación", ["Quiénes somos", "Estadísticas", "Control del modelo",
                                          "Predicción", "Vuelos registrados", "Asistente IA"])
TIPOS_GRAFICO = [
    ("roc_sensibilidad", "Curva ROC y sensibilidad"),
    ("comparativa_modelos", "Comparativa de modelos"),
    ("matriz_importancia", "Matriz de confusión e importancia"),
    ("heatmap", "Mapa de calor de correlaciones"),
    ("cross_validation", "Validación cruzada"),
]
REFRESCO_S = 3  # segundos entre actualizaciones de "Vuelos registrados"


def get(ruta, **kw):
    r = requests.get(f"{API}{ruta}", timeout=kw.pop("timeout", 15), **kw)
    r.raise_for_status()
    return r.json()


# --- API caida: error claro y paramos ---
try:
    ESTAT = get("/estat", timeout=5)
except Exception as e:
    st.error(f"No puedo conectar con la API en {API}: {e}")
    st.stop()

if "modelo_ver" not in st.session_state:
    st.session_state["modelo_ver"] = 0  # sube al reentrenar para invalidar la cache de graficos


@st.cache_data(show_spinner=False, ttl=300)
def cargar_grafico(api, tipo, vuelo_json, ver):
    r = requests.post(f"{api}/grafico", json={"tipo_grafico": tipo, "vuelo": vuelo_json}, timeout=120)
    r.raise_for_status()
    return r.json()


# ======================================================================
if PAGINA == "Quiénes somos":
    info = get("/quienes_somos")
    st.title(info["titulo"])    
    st.subheader("¿Qué hacemos?")
    st.write(info["que_hacemos"])
    st.subheader("Casos de uso")
    for caso in info["casos_uso"]:
        with st.container(border=True):
            st.markdown(f"**{caso['titulo']}**")
            st.write(caso["descripcion"])
    st.subheader("Arquitectura")
    st.write(info["arquitectura"])
    st.code("[Unity App - Android]  ⇄  [API REST - Python (FastAPI)]  ⇄  [Streamlit App]", language="text")

# ======================================================================
elif PAGINA == "Estadísticas":
    st.title("Estadísticas del modelo")
    meta = get("/metadata")
    c1, c2, c3 = st.columns(3)
    c1.metric("Filas del dataset", f"{meta['filas_totales']:,}")
    c2.metric("Muestra de entrenamiento", f"{meta['sample_actual']:,}")
    c3.metric("Umbral óptimo (Youden)", f"{ESTAT['umbral']:.3f}")

    with st.expander("Vuelo de ejemplo para la curva ROC / sensibilidad"):
        a, b, c = st.columns(3)
        base_fare = a.number_input("Tarifa base (USD)", 50.0, 10000.0, 950.0)
        taxes = b.number_input("Tasas (USD)", 0.0, 2000.0, 210.0)
        stops = c.selectbox("Escalas", [0, 1, 2, 3], index=1)
        d, e, f = st.columns(3)
        region = d.selectbox("Región", meta["regiones"],
                             index=meta["regiones"].index("NORTH AMERICA") if "NORTH AMERICA" in meta["regiones"] else 0)
        airline = e.selectbox("Aerolínea", meta["aerolineas"],
                              index=meta["aerolineas"].index("IB") if "IB" in meta["aerolineas"] else 0)
        month = f.slider("Mes", 1, 12, 7)
    vuelo = {"base_fare": base_fare, "taxes": taxes, "stops": stops, "passengers": 15.0,
             "airline_share": 35.0, "region": region, "airline": airline, "month": month}

    for tipo, titulo in TIPOS_GRAFICO:
        st.subheader(titulo)
        try:
            g = cargar_grafico(API, tipo, vuelo, st.session_state["modelo_ver"])
        except Exception as e:
            st.warning(f"No se pudo generar el gráfico «{titulo}»: {e}")
            continue
        st.caption(g["intro"])
        st.image(base64.b64decode(g["imagen_b64"]), width="stretch")
        if "auc_mean" in g:
            m1, m2, m3, m4 = st.columns(4)
            m1.metric("ROC AUC medio", f"{g['auc_mean']:.4f}")
            m2.metric("ROC AUC desv.", f"±{g['auc_std']:.4f}")
            m3.metric("F1 medio", f"{g['f1_mean']:.4f}")
            m4.metric("F1 desv.", f"±{g['f1_std']:.4f}")
        if "tabla" in g:
            st.dataframe(pd.DataFrame(g["tabla"]), width="stretch", hide_index=True)
        st.info(g["interpretacion"])

# ======================================================================
elif PAGINA == "Control del modelo":
    st.title("Control del modelo")
    st.write("Reentrena el Random Forest (y los demás modelos de comparación) desde el panel. "
             "El mismo modelo lo usa Unity en `/predecir`.")
    meta = get("/metadata")
    st.info(f"Modelo actual: {meta['sample_actual']:,} filas de entrenamiento sobre {meta['filas_totales']:,} "
            f"filas del dataset. Umbral óptimo actual: {ESTAT['umbral']:.3f}.")
    sample = st.number_input("Tamaño de muestra (0 = dataset completo)", 0, 1_000_000, 30000, step=5000)
    archivo = st.file_uploader("CSV opcional (formato MAD17); si no subes nada se usa el dataset actual", type=["csv"])
    if st.button("Reentrenar modelo", type="primary"):
        files = {"file": (archivo.name, archivo.getvalue(), "text/csv")} if archivo is not None else None
        with st.spinner("Entrenando 7 modelos + validación cruzada…"):
            try:
                r = requests.post(f"{API}/cargar_y_entrenar", data={"sample_size": int(sample)},
                                  files=files, timeout=1800)
                r.raise_for_status()
                res = r.json()
            except Exception as e:
                st.error(f"No se pudo reentrenar: {e}")
                st.stop()
        st.session_state["modelo_ver"] += 1
        st.success(res["mensaje"])
        m1, m2, m3 = st.columns(3)
        m1.metric("AUC Random Forest", f"{res['auc_rf']:.4f}")
        m2.metric("Umbral óptimo (Youden)", f"{res['umbral_optimo']:.4f}")
        m3.metric("Muestra entrenada", f"{res['muestra_entrenada']:,}")
        st.caption(f"{res['filas_totales']:,} filas totales · {len(res['regiones'])} regiones · "
                   f"{len(res['aerolineas'])} aerolíneas")

# ======================================================================
elif PAGINA == "Predicción":
    st.title("Predicción de cabina o precio")
    df = pd.DataFrame(get("/destinos"))
    st.subheader("Destinos del dataset MAD17")
    st.map(df[["lat", "lon"]])
    st.dataframe(df[["iata", "ciudad", "pais", "region", "pasajeros", "pct_premium", "fuente"]], width="stretch")

    st.subheader("Simulador de vuelo")
    modo = st.radio(
        "¿Qué deseas deducir?",
        ["Predecir tipo de cabina (a partir del precio)", "Deducir tarifa base (a partir de la cabina)"],
        horizontal=True
    )

    destino = st.selectbox("Destino", df["iata"].tolist())
    det = get(f"/destinos/{destino}")
    region_dest = df.loc[df["iata"] == destino, "region"].iloc[0]
    aerolinea = st.selectbox("Aerolínea", det["aerolineas"])
    mes = st.slider("Mes", 1, 12, 7)

    if modo.startswith("Predecir tipo de cabina"):
        tarifa = st.number_input("Tarifa base (USD)", 10.0, 10000.0, float(det["tarifa_base"]))
        body = {"destino": destino, "aerolinea": aerolinea, "escalas": det["escalas"], "mes": mes,
                "tarifa_base": tarifa, "tasas": det["tasas"], "pasajeros": det["pasajeros"],
                "cuota_aerolinea": det["cuota_aerolinea"]}
        st.session_state["vuelo_elegido"] = body

        c1, c2 = st.columns(2)
        if c1.button("Predecir cabina"):
            r = requests.post(f"{API}/predecir", json=body, timeout=20).json()
            st.metric("P(Premium)", f"{r['prob_premium']*100:.1f}%", r["clase"])
            st.caption(f"Umbral óptimo de decisión: {r['umbral']*100:.1f}%")
        if c2.button("Registrar vuelo"):
            requests.post(f"{API}/registrar", json=body, timeout=20).raise_for_status()
            st.success("Vuelo registrado (aparece en «Vuelos registrados»)")
    else:
        cabina_sel = st.selectbox("Tipo de cabina", ["Discount Coach (0)", "Cabina Premium (1)"])
        cabina_val = 1 if "1" in cabina_sel else 0
        body_precio = {
            "cabina": cabina_val,
            "taxes": det["tasas"],
            "stops": det["escalas"],
            "passengers": det["pasajeros"],
            "airline_share": det["cuota_aerolinea"],
            "region": region_dest,
            "airline": aerolinea,
            "month": mes,
        }
        if st.button("Deducir precio del billete"):
            r = requests.post(f"{API}/predecir_vuelo", json=body_precio, timeout=20).json()
            m1, m2 = st.columns(2)
            m1.metric("Tarifa base estimada", f"${r['precio_base_estimado']:.2f} USD")
            m2.metric("Precio total (con tasas)", f"${r['precio_total_estimado']:.2f} USD")
            st.info(r["explicacion"])
# ======================================================================
elif PAGINA == "Vuelos registrados":
    st.title("Vuelos registrados")
    st.caption(f"Incluye los vuelos enviados desde Unity. Se actualiza solo cada {REFRESCO_S} s.")

    @st.fragment(run_every=REFRESCO_S)
    def vuelos():
        try:
            hist = get("/historial", timeout=10)
        except Exception as e:
            st.warning(f"No puedo leer el historial: {e}")
            return
        if hist:
            h = pd.DataFrame(hist)
            st.metric("Vuelos registrados", len(h))
            st.map(h[["lat", "lon"]])
            st.dataframe(h[["id", "fecha", "destino", "aerolinea", "mes", "tarifa_base", "prob_premium", "clase"]],
                         width="stretch", hide_index=True)
        else:
            st.info("Aún no hay vuelos registrados")

    vuelos()
    if st.button("Borrar historial"):
        requests.delete(f"{API}/historial", timeout=10).raise_for_status()
        st.success("Historial borrado")
        st.rerun()

# ======================================================================
else:
    # Chat con Ollama: mismo patron que xat_ollama/app.py de clase (historial en session_state,
    # st.chat_message, st.chat_input, spinner, errores 400/422/502 y tiempo de respuesta).
    st.title("Asistente IA")
    st.write("Pregunta tus dudas sobre el modelo, los destinos o los vuelos.")

    # Inicialitzem l'historial només una vegada per sessió.
    if "historial_ia" not in st.session_state:
        st.session_state["historial_ia"] = []

    vuelo_elegido = st.session_state.get("vuelo_elegido")
    adjuntar = st.checkbox(
        f"Incluir el vuelo elegido en «Predicción» ({vuelo_elegido['destino']}, {vuelo_elegido['aerolinea']})"
        if vuelo_elegido else "Incluir el vuelo elegido en «Predicción» (primero elige uno en esa página)",
        key="adjuntar_vuelo", disabled=vuelo_elegido is None)

    # Aquest botó elimina l'historial de la sessió actual.
    if st.button("Nueva conversación", key="nueva_conversa"):
        st.session_state["historial_ia"] = []

    # En cada reexecució tornem a mostrar els missatges guardats (no es consulta la API).
    for missatge in st.session_state["historial_ia"]:
        with st.chat_message(missatge["role"]):
            st.write(missatge["content"])
            if "temps" in missatge:
                st.caption(f"Tiempo de respuesta: {missatge['temps']:.2f} s")

    text = st.chat_input("Escribe tu mensaje")

    if text:
        if not text.strip():
            st.warning("Escribe un mensaje con contenido.")
        else:
            nou_missatge = {"role": "user", "content": text}
            # Llista nova amb l'historial i la pregunta; l'historial guardat no es toca encara.
            conversa = st.session_state["historial_ia"] + [nou_missatge]
            # Enviem una còpia de la conversa sense les claus dels temps.
            conversa_api = [{"role": m["role"], "content": m["content"]} for m in conversa]
            cuerpo = {"missatges": conversa_api}
            if adjuntar and vuelo_elegido:
                cuerpo["vuelo"] = vuelo_elegido

            with st.chat_message("user"):
                st.write(text)

            try:
                with st.spinner("El modelo está generando la respuesta..."):
                    inici = time.perf_counter()
                    resposta = requests.post(f"{API}/xat", json=cuerpo, timeout=150)
                    temps = time.perf_counter() - inici

                # Aquests errors del backend inclouen un missatge de text.
                if resposta.status_code in (400, 404, 502):
                    st.error(resposta.json()["detail"])
                elif resposta.status_code == 422:
                    st.error("La conversación enviada no tiene el formato esperado.")
                else:
                    resposta.raise_for_status()
                    dades = resposta.json()
                    missatge_assistent = {"role": "assistant", "content": dades["resposta"], "temps": temps}
                    # Només es guarda si la consulta ha acabat correctament.
                    st.session_state["historial_ia"] = conversa + [missatge_assistent]
                    with st.chat_message("assistant"):
                        st.write(dades["resposta"])
                        st.caption(f"Tiempo de respuesta: {temps:.2f} s")

            except requests.exceptions.Timeout:
                st.error("Se ha superado el tiempo de espera de la consulta.")
            except requests.exceptions.ConnectionError:
                st.error("No se ha podido conectar con la API. Comprueba que el backend esté en funcionamiento.")
            except requests.exceptions.RequestException:
                st.error("Se ha producido un error en la consulta.")
