# -*- coding: utf-8 -*-
# Tests del panel con streamlit.testing.v1.AppTest contra una API real en el puerto 8001.
# Arranque de la API:  cd api && uvicorn api:app --port 8001   (si no responde, se omiten los tests)
from pathlib import Path

import pytest
import requests
from streamlit.testing.v1 import AppTest

API = "http://127.0.0.1:8001"
PANEL = str(Path(__file__).resolve().parents[1] / "panel_vuelos.py")
PAGINAS = ["Quiénes somos", "Estadísticas", "Control del modelo", "Predicción", "Vuelos registrados", "Asistente IA"]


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


def test_navegacion_tiene_las_seis_secciones():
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


# ---------------- S10: pagina "Asistente IA" (como xat_ollama/app.py de clase) ----------------
import socket  # noqa: E402


class RespuestaFalsa:
    def __init__(self, codigo=200, datos=None):
        self.status_code, self._datos = codigo, datos or {}

    def json(self):
        return self._datos

    def raise_for_status(self):
        if self.status_code >= 400:
            raise requests.exceptions.HTTPError(str(self.status_code))


@pytest.fixture
def xat_falso(monkeypatch):
    """Intercepta solo POST /xat; el resto de peticiones van a la API real."""
    enviados = []
    original = requests.post

    def post(url, *a, **kw):
        if url.endswith("/xat"):
            enviados.append(kw["json"])
            return RespuestaFalsa(200, {"resposta": "Respuesta simulada"})
        return original(url, *a, **kw)

    monkeypatch.setattr(requests, "post", post)
    return enviados


def test_asistente_renderiza_sin_excepciones():
    at = abrir("Asistente IA")
    assert not at.exception, [e.value for e in at.exception]
    assert len(at.error) == 0
    assert len(at.chat_input) == 1 and len(at.chat_message) == 0


def test_asistente_muestra_respuesta_y_tiempo(xat_falso):
    at = abrir("Asistente IA")
    at.chat_input[0].set_value("Hola").run()
    assert not at.exception
    assert xat_falso == [{"missatges": [{"role": "user", "content": "Hola"}]}]  # sin vuelo por defecto
    roles = [m.name for m in at.chat_message]
    assert roles == ["user", "assistant"]
    assert "Respuesta simulada" in at.chat_message[1].markdown[0].value
    assert "Tiempo de respuesta" in at.chat_message[1].caption[0].value


def test_asistente_conserva_historial_y_nueva_conversacion(xat_falso):
    at = abrir("Asistente IA")
    at.chat_input[0].set_value("Uno").run()
    at.chat_input[0].set_value("Dos").run()
    assert [m["role"] for m in xat_falso[1]["missatges"]] == ["user", "assistant", "user"]
    assert "temps" not in str(xat_falso[1])
    assert len(at.chat_message) == 4
    at.button(key="nueva_conversa").click().run()
    assert len(at.chat_message) == 0


def test_asistente_adjunta_el_vuelo_de_prediccion(xat_falso):
    at = abrir("Predicción")
    at.selectbox[0].select("NYC").run()
    at.sidebar.radio[0].set_value("Asistente IA").run()
    at.checkbox(key="adjuntar_vuelo").check().run()
    at.chat_input[0].set_value("Es premium?").run()
    vuelo = xat_falso[0]["vuelo"]
    assert vuelo["destino"] == "NYC" and {"aerolinea", "tarifa_base", "tasas"} <= set(vuelo)


def test_asistente_error_502_se_muestra(monkeypatch):
    original = requests.post
    monkeypatch.setattr(requests, "post", lambda url, *a, **kw: RespuestaFalsa(502, {"detail": "Ollama caído"})
                        if url.endswith("/xat") else original(url, *a, **kw))
    at = abrir("Asistente IA")
    at.chat_input[0].set_value("Hola").run()
    assert [e.value for e in at.error] == ["Ollama caído"]
    assert len(at.chat_message) == 1  # solo la pregunta; no se guarda en el historial


def _ollama_vivo():
    try:
        socket.create_connection(("127.0.0.1", 11434), timeout=1).close()
        return True
    except OSError:
        return False


@pytest.mark.skipif(not _ollama_vivo(), reason="Ollama no responde en 127.0.0.1:11434")
def test_asistente_con_api_y_ollama_reales():
    at = abrir("Asistente IA")
    at.chat_input[0].set_value("Di hola en una frase corta.").run()
    assert not at.exception and len(at.error) == 0
    assert at.chat_message[1].markdown[0].value.strip()
