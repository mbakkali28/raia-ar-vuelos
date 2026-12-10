# -*- coding: utf-8 -*-
import base64
import requests
import pandas as pd
import streamlit as st

API_URL = "http://127.0.0.1:8000"

st.set_page_config(
    page_title="AeroSegment AI - FastAPI + Streamlit",
    page_icon="✈️",
    layout="wide"
)

# ==============================================================================
# GESTIÓN DE ESTADO DE SESIÓN (st.session_state como en StreamliAdvanced.pdf)
# ==============================================================================
if "seccion_activa" not in st.session_state:
    st.session_state.seccion_activa = "quienes_somos"

if "vuelo_actual" not in st.session_state:
    st.session_state.vuelo_actual = {
        "base_fare": 950.0,
        "taxes": 210.0,
        "stops": 1,
        "passengers": 15.0,
        "airline_share": 35.0,
        "region": "NORTH AMERICA",
        "airline": "IB",
        "month": 7
    }

if "ultima_prediccion" not in st.session_state:
    st.session_state.ultima_prediccion = None


def consultar_metadata():
    try:
        r = requests.get(f"{API_URL}/metadata", timeout=5)
        if r.status_code == 200:
            return r.json()
    except requests.exceptions.RequestException:
        return None
    return None


# ==============================================================================
# BARRA LATERAL CON LOS 4 BOTONES SOLICITADOS
# ==============================================================================
st.sidebar.title("✈️ AeroSegment AI")
st.sidebar.caption("Arquitectura Cliente-Servidor (Streamlit → FastAPI)")
st.sidebar.markdown("---")

if st.sidebar.button("1. 🏢 Quiénes somos", width="stretch"):
    st.session_state.seccion_activa = "quienes_somos"

if st.sidebar.button("2. 📂 Cargar CSV y Muestra", width="stretch"):
    st.session_state.seccion_activa = "cargar_csv"

if st.sidebar.button("3. 🛫 Características del Vuelo", width="stretch"):
    st.session_state.seccion_activa = "vuelo"

if st.sidebar.button("4. 📊 Gráficos y Resultados", width="stretch"):
    st.session_state.seccion_activa = "graficos"

st.sidebar.markdown("---")
meta = consultar_metadata()
if meta is None:
    st.sidebar.error("🔴 Servidor FastAPI desconectado.\nArranca `uvicorn backend_fastapi:app --reload`")
    st.stop()
else:
    if meta["cargado"]:
        st.sidebar.success(
            f"🟢 FastAPI conectado\n\n"
            f"• Filas dataset: **{meta['filas_totales']:,}**\n\n"
            f"• Muestra activa: **{meta['sample_actual']:,}**"
        )
    else:
        st.sidebar.warning("🟡 FastAPI conectado, pero sin CSV cargado. Ve al botón 2.")


# ==============================================================================
# VISTA 1: BOTÓN "QUIÉNES SOMOS"
# ==============================================================================
if st.session_state.seccion_activa == "quienes_somos":
    resp = requests.get(f"{API_URL}/quienes_somos").json()

    st.title(f"🏢 {resp['titulo']}")
    st.subheader(resp["subtitulo"])
    st.markdown("---")

    st.markdown("### 🎯 ¿Qué hacemos y qué presenta este proyecto?")
    st.info(resp["que_hacemos"])

    st.markdown("### 💼 Aplicabilidad en la Industria Aeronáutica (Propuesta de Valor)")
    cols = st.columns(2)
    for idx, caso in enumerate(resp["casos_uso"]):
        with cols[idx]:
            st.markdown(f"#### {caso['titulo']}")
            st.write(caso["descripcion"])

    st.markdown("---")
    st.caption(f"⚙️ **Arquitectura técnica:** {resp['arquitectura']}")


# ==============================================================================
# VISTA 2: BOTÓN "CARGAR CSV Y TAMAÑO DE MUESTRA"
# ==============================================================================
elif st.session_state.seccion_activa == "cargar_csv":
    st.title("📂 Carga de Dataset CSV y Configuración de Muestra")
    st.caption(
        "Arrastra tu archivo CSV (por ejemplo `MAD17.csv`) y selecciona cuántas filas deseas utilizar "
        "para entrenar los 7 modelos en el servidor FastAPI."
    )

    with st.form("form_csv_muestra"):
        uploaded_file = st.file_uploader(
            "Arrastra aquí tu archivo CSV (opcional si ya está cargado el de por defecto):",
            type=["csv"]
        )
        opcion_muestra = st.selectbox(
            "Selecciona el tamaño de la muestra de entrenamiento:",
            options=[10000, 30000, 50000, 100000, "Dataset completo (todas las filas)"],
            index=1
        )
        enviar_csv = st.form_submit_button("🚀 Enviar a FastAPI y Entrenar Modelos")

    if enviar_csv:
        sample_int = 0 if isinstance(opcion_muestra, str) else int(opcion_muestra)
        files_payload = None
        if uploaded_file is not None:
            files_payload = {"file": (uploaded_file.name, uploaded_file.getvalue(), "text/csv")}

        with st.spinner("Enviando archivo al backend FastAPI y entrenando los 7 clasificadores..."):
            r = requests.post(
                f"{API_URL}/cargar_y_entrenar",
                data={"sample_size": sample_int},
                files=files_payload,
                timeout=180
            )

        if r.status_code == 200:
            res_train = r.json()
            st.success(res_train["mensaje"])
            c1, c2, c3, c4 = st.columns(4)
            c1.metric("Filas Totales CSV", f"{res_train['filas_totales']:,}")
            c2.metric("Muestra Entrenada", f"{res_train['muestra_entrenada']:,}")
            c3.metric("ROC AUC (Random Forest)", f"{res_train['auc_rf']:.4f}")
            c4.metric("Umbral Óptimo Youden", f"{res_train['umbral_optimo']*100:.2f}%")
        else:
            st.error(f"Error en FastAPI: {r.text}")


# ==============================================================================
# VISTA 3: BOTÓN "CARACTERÍSTICAS DEL VUELO"
# ==============================================================================
elif st.session_state.seccion_activa == "vuelo":
    st.title("🛫 Configuración de Características del Vuelo")
    st.caption(
        "Selecciona un perfil de vuelo predeterminado o introduce manualmente los 8 parámetros comerciales. "
        "Al pulsar el botón, Streamlit enviará los datos en formato JSON al servidor FastAPI para predecir la cabina."
    )

    if not meta["cargado"]:
        st.warning("Primero debes cargar un CSV en el botón **2. Cargar CSV y Muestra**.")
        st.stop()

    presets = {
        "Ejemplo Base (Madrid -> Norteamérica, IB)": {
            "base_fare": 950.0, "taxes": 210.0, "stops": 1, "passengers": 15.0,
            "airline_share": 35.0, "region": "NORTH AMERICA", "airline": "IB", "month": 7
        },
        "Vuelo Low-Cost Europeo (Turista Barato)": {
            "base_fare": 95.0, "taxes": 45.0, "stops": 0, "passengers": 450.0,
            "airline_share": 42.0, "region": "WESTERN EUROPE", "airline": "FR", "month": 5
        },
        "Vuelo Corporativo Intercontinental (Business)": {
            "base_fare": 2150.0, "taxes": 380.0, "stops": 0, "passengers": 12.0,
            "airline_share": 55.0, "region": "NORTH AMERICA", "airline": "AA", "month": 10
        },
        "Caso Fronterizo (Turista Caro / Última Hora)": {
            "base_fare": 520.0, "taxes": 170.0, "stops": 1, "passengers": 4.0,
            "airline_share": 22.0, "region": "FAR EAST ASIA", "airline": "BA", "month": 8
        }
    }

    preset_elegido = st.selectbox("Cargar vuelo predeterminado:", options=list(presets.keys()))
    if st.button("Aplicar valores del vuelo predeterminado"):
        st.session_state.vuelo_actual = presets[preset_elegido].copy()

    v = st.session_state.vuelo_actual
    regiones = meta["regiones"]
    aerolineas = meta["aerolineas"]

    with st.form("form_vuelo"):
        col_a, col_b = st.columns(2)
        with col_a:
            base_fare = st.number_input("1. Tarifa base media (USD)", min_value=10.0, max_value=10000.0, value=float(v["base_fare"]), step=25.0)
            taxes = st.number_input("2. Tasas e impuestos (USD)", min_value=0.0, max_value=3000.0, value=float(v["taxes"]), step=10.0)
            stops = st.selectbox("3. Número de escalas", options=[0, 1, 2, 3], index=int(v["stops"]),
                                 format_func=lambda x: "0 (Directo / NON-STOP)" if x == 0 else f"{x} escala(s)")
            passengers = st.number_input("4. Pasajeros mensuales en la ruta", min_value=1.0, max_value=20000.0, value=float(v["passengers"]), step=5.0)

        with col_b:
            airline_share = st.slider("5. Cuota de mercado aerolínea (%)", min_value=0.0, max_value=100.0, value=float(v["airline_share"]), step=1.0)
            idx_reg = regiones.index(v["region"]) if v["region"] in regiones else 0
            region = st.selectbox("6. Región de destino", options=regiones, index=idx_reg)
            idx_air = aerolineas.index(v["airline"]) if v["airline"] in aerolineas else 0
            airline = st.selectbox("7. Código IATA Aerolínea", options=aerolineas, index=idx_air)
            month = st.slider("8. Mes del año", min_value=1, max_value=12, value=int(v["month"]))

        predecir_btn = st.form_submit_button("🔮 Consultar Predicción a FastAPI")

    if predecir_btn:
        payload = {
            "base_fare": base_fare, "taxes": taxes, "stops": stops, "passengers": passengers,
            "airline_share": airline_share, "region": region, "airline": airline, "month": month
        }
        st.session_state.vuelo_actual = payload
        r = requests.post(f"{API_URL}/predecir", json=payload, timeout=15)
        if r.status_code == 200:
            st.session_state.ultima_prediccion = r.json()

    if st.session_state.ultima_prediccion is not None:
        pred = st.session_state.ultima_prediccion
        st.markdown("---")
        st.subheader("🎯 Respuesta del Servidor FastAPI")
        c1, c2, c3, c4 = st.columns(4)
        c1.metric("Clasificación Final", pred["clasificacion"])
        c2.metric("Probabilidad P(Premium)", f"{pred['probabilidad']*100:.2f}%",
                  delta=f"{(pred['probabilidad'] - pred['umbral_optimo'])*100:+.2f}% vs umbral")
        c3.metric("Umbral Óptimo (Youden)", f"{pred['umbral_optimo']*100:.2f}%")
        c4.metric("ROC AUC Modelo", f"{pred['auc_rf']:.4f}")

        if pred["prediccion_binaria"] == 1:
            st.success(pred["explicacion"])
        else:
            st.info(pred["explicacion"])


# ==============================================================================
# VISTA 4: BOTÓN "GRÁFICOS Y RESULTADOS"
# ==============================================================================
elif st.session_state.seccion_activa == "graficos":
    st.title("📊 Gráficos Analíticos y Explicación de Resultados")
    st.caption(
        "Selecciona qué gráficos deseas solicitar al servidor FastAPI. Cada visualización incluye "
        "una explicación previa de qué representa y una lectura analítica automática de sus resultados."
    )

    if not meta["cargado"]:
        st.warning("Primero debes cargar un CSV en el botón **2. Cargar CSV y Muestra**.")
        st.stop()

    opciones_graficos = {
        "1. Curva ROC y Sensibilidad sobre Vuelo Introducido": "roc_sensibilidad",
        "2. Comparativa de los 7 Modelos (Accuracy, Precision, Recall, F1, AUC)": "comparativa_modelos",
        "3. Matriz de Confusión e Importancia de Atributos": "matriz_importancia",
        "4. Heatmap de Correlación entre Variables": "heatmap",
        "5. Validación Cruzada Estratificada (5-Fold CV)": "cross_validation"
    }

    seleccionados = st.multiselect(
        "Elige los gráficos que quieres visualizar:",
        options=list(opciones_graficos.keys()),
        default=[
            "1. Curva ROC y Sensibilidad sobre Vuelo Introducido",
            "2. Comparativa de los 7 Modelos (Accuracy, Precision, Recall, F1, AUC)",
            "3. Matriz de Confusión e Importancia de Atributos"
        ]
    )

    for titulo_graf in seleccionados:
        clave_api = opciones_graficos[titulo_graf]
        st.subheader(titulo_graf)

        with st.spinner(f"Solicitando gráfico '{titulo_graf}' a FastAPI..."):
            r = requests.post(
                f"{API_URL}/grafico",
                json={"tipo_grafico": clave_api, "vuelo": st.session_state.vuelo_actual},
                timeout=30
            )

        if r.status_code == 200:
            data_g = r.json()
            st.caption(f"**¿Qué representa?** {data_g['intro']}")

            img_bytes = base64.b64decode(data_g["imagen_b64"])
            st.image(img_bytes, width="stretch")

            st.caption(f"📝 **Interpretación de resultados:** {data_g['interpretacion']}")

            if "tabla" in data_g:
                with st.expander("Ver tabla numérica detallada"):
                    st.dataframe(pd.DataFrame(data_g["tabla"]), width="stretch")

            st.markdown("---")
        else:
            st.error(f"Error al generar el gráfico: {r.text}")
