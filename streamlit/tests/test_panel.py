# -*- coding: utf-8 -*-
# Tests del panel con streamlit.testing.v1.AppTest contra una API real en el puerto 8001.
# Arranque de la API:  cd api && uvicorn api:app --port 8001   (si no responde, se omiten los tests)
from pathlib import Path

import pytest
import requests
from streamlit.testing.v1 import AppTest

API = "http://127.0.0.1:8001"
PANEL = str(Path(__file__).resolve().parents[1] / "panel_vuelos.py")
PAGINAS = ["Quiénes somos", "Estadísticas", "Control del modelo", "Predicción", "Vuelos registrados"]


@pytest.fixture(scope="session", autouse=True)
def api_viva():
    try:
        requests.get(f"{API}/estat", timeout=3).raise_for_status()
    except Exception as e:
        pytest.skip(f"La API no responde en {API} (arrancala con: cd api && uvicorn api:app --port 8001): {e}")


def abrir(pagina):
    at = AppTest.from_file(PANEL, default_timeout=120).run()
    at.sidebar.radio[0].set_value(pagina).run()
    return at


@pytest.mark.parametrize("pagina", PAGINAS)
def test_pagina_sin_excepciones(pagina):
    at = abrir(pagina)
    assert not at.exception, [e.value for e in at.exception]
    assert len(at.error) == 0


def test_navegacion_tiene_las_cinco_secciones():
    at = AppTest.from_file(PANEL, default_timeout=120).run()
    assert list(at.sidebar.radio[0].options) == PAGINAS


def test_api_caida_muestra_error():
    at = AppTest.from_file(PANEL, default_timeout=60).run()
    at.sidebar.text_input[0].set_value("http://127.0.0.1:9").run()
    assert len(at.error) == 1 and "No puedo conectar" in at.error[0].value


def test_estadisticas_renderiza_imagen():
    at = abrir("Estadísticas")
    assert len(at.get("image")) >= 1


def test_prediccion_muestra_metrica():
    at = abrir("Predicción")
    at.button[0].click().run()
    assert not at.exception
    assert len(at.metric) == 1
    assert at.metric[0].label == "P(Premium)"


def test_vuelos_registrados_muestra_vuelo():
    try:
        d = requests.get(f"{API}/destinos/NYC", timeout=10).json()
        body = {"destino": "NYC", "aerolinea": d["aerolineas"][0], "escalas": d["escalas"], "mes": 7,
                "tarifa_base": d["tarifa_base"], "tasas": d["tasas"]}
        reg = requests.post(f"{API}/registrar", json=body, timeout=20).json()
        at = abrir("Vuelos registrados")
        assert not at.exception
        tablas = [df.value for df in at.dataframe]
        assert any(reg["id"] in t["id"].values and "NYC" in t["destino"].values for t in tablas)
    finally:
        requests.delete(f"{API}/historial", timeout=10)
        reg_json = Path(__file__).resolve().parents[2] / "api" / "registro.json"
        if reg_json.exists():
            reg_json.unlink()
