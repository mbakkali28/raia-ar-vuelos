# -*- coding: utf-8 -*-
# Panel Streamlit que habla con la API (no entrena nada: lo hace api.py)
# Arranque (desde streamlit/):  streamlit run panel_vuelos.py --server.port 8502
import pandas as pd
import requests
import streamlit as st

API = st.sidebar.text_input("URL de la API", "http://127.0.0.1:8001")
st.title("Vuelos desde Madrid - Panel")

try:
    destinos = requests.get(f"{API}/destinos", timeout=10).json()
except Exception as e:
    st.error(f"No puedo conectar con la API: {e}")
    st.stop()

df = pd.DataFrame(destinos)
st.subheader("Destinos del dataset MAD17")
st.map(df[["lat", "lon"]])
st.dataframe(df[["iata", "ciudad", "pais", "region", "pasajeros", "pct_premium"]], use_container_width=True)

st.subheader("Predecir y registrar un vuelo")
destino = st.selectbox("Destino", df["iata"].tolist())
det = requests.get(f"{API}/destinos/{destino}", timeout=10).json()
aerolinea = st.selectbox("Aerolinea", det["aerolineas"])
mes = st.slider("Mes", 1, 12, 7)
tarifa = st.number_input("Tarifa base (USD)", 10.0, 10000.0, float(det["tarifa_base"]))
body = {"destino": destino, "aerolinea": aerolinea, "escalas": det["escalas"], "mes": mes,
        "tarifa_base": tarifa, "tasas": det["tasas"], "pasajeros": det["pasajeros"],
        "cuota_aerolinea": det["cuota_aerolinea"]}
c1, c2 = st.columns(2)
if c1.button("Predecir"):
    r = requests.post(f"{API}/predecir", json=body, timeout=20).json()
    st.metric("P(Premium)", f"{r['prob_premium']*100:.1f}%", r["clase"])
if c2.button("Registrar vuelo"):
    requests.post(f"{API}/registrar", json=body, timeout=20)
    st.success("Vuelo registrado")

st.subheader("Vuelos registrados")
hist = requests.get(f"{API}/historial", timeout=10).json()
if hist:
    h = pd.DataFrame(hist)
    st.dataframe(h[["id", "fecha", "destino", "aerolinea", "mes", "tarifa_base", "prob_premium", "clase"]])
    st.map(h[["lat", "lon"]])
else:
    st.info("Aun no hay vuelos registrados")
