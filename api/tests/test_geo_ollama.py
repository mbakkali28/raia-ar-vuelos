# -*- coding: utf-8 -*-
# Tests de geo_ollama.py (S11): parseo, validacion y flujo con Ollama simulado. Ejecutar: python -m pytest api/tests -q
import sys
from pathlib import Path
from types import SimpleNamespace

import pandas as pd
import pytest

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import geo_ollama as geo  # noqa: E402

CENTROIDES = {"WESTERN EUROPE": (48.0, 5.0)}


def test_parsear_json_limpio():
    assert geo.parsear_respuesta('{"lat": 41.9, "lon": 12.5}') == (41.9, 12.5)


def test_parsear_json_incrustado_en_texto():
    txt = 'Claro, aqui tienes:\n```json\n{"lat": "41.9", "lon": 12.5}\n```\nEspero que ayude.'
    assert geo.parsear_respuesta(txt) == (41.9, 12.5)


@pytest.mark.parametrize("txt", ["", "no se", '{"lat": 1}', '{"lat": "abc", "lon": 2}', "{roto", None, '[1,2]'])
def test_parsear_malformado_devuelve_none(txt):
    assert geo.parsear_respuesta(txt) is None


def test_validar_acepta_punto_plausible():
    assert geo.validar(41.9, 12.5, "WESTERN EUROPE", CENTROIDES) == (True, "ok")


@pytest.mark.parametrize("lat,lon", [(91, 0.5), (-91, 10), (10, 181), (10, -181)])
def test_validar_rechaza_fuera_de_rango(lat, lon):
    ok, motivo = geo.validar(lat, lon, "WESTERN EUROPE", CENTROIDES)
    assert not ok and "rango" in motivo


def test_validar_rechaza_cero_cero():
    ok, motivo = geo.validar(0, 0, "WESTERN EUROPE", CENTROIDES)
    assert not ok and "0,0" in motivo


def test_validar_rechaza_no_numerico():
    assert geo.validar(float("nan"), 3, "WESTERN EUROPE", CENTROIDES)[0] is False


def test_validar_rechaza_lejos_de_la_region():
    ok, motivo = geo.validar(-33.9, 151.2, "WESTERN EUROPE", CENTROIDES)  # Sidney
    assert not ok and "region" in motivo


def test_validar_region_sin_centroide_solo_comprueba_rango():
    assert geo.validar(-33.9, 151.2, "OTRA", CENTROIDES)[0] is True


def test_centroides_por_region():
    mad = pd.DataFrame({"Destination City": ["AAA", "BBB", "CCC"],
                        "Destination Region Name": ["R1", "R1", "R2"]})
    dest = pd.DataFrame({"iata": ["AAA", "BBB"], "lat": [10.0, 20.0], "lon": [30.0, 50.0]})
    c = geo.centroides_por_region(mad, dest)
    assert c == {"R1": (15.0, 40.0)}  # R2 no tiene coordenadas conocidas


class Cliente:
    def __init__(self, texto):
        self.llamadas = []
        self.chat = SimpleNamespace(completions=SimpleNamespace(create=self._c))
        self._t = texto

    def _c(self, **kw):
        self.llamadas.append(kw)
        return SimpleNamespace(choices=[SimpleNamespace(message=SimpleNamespace(content=self._t))])


def test_pedir_coordenadas_usa_modelo_y_parsea():
    c = Cliente('{"lat": 41.9, "lon": 12.5}')
    assert geo.pedir_coordenadas(c, "ROM", "ROME", "ITALY") == (41.9, 12.5)
    kw = c.llamadas[0]
    assert kw["model"] == geo.MODEL and kw["stream"] is False
    assert "ROM" in kw["messages"][-1]["content"] and "ITALY" in kw["messages"][-1]["content"]


def test_procesar_acepta_rechaza_e_idempotente(tmp_path):
    faltan = pd.DataFrame({"Destination City": ["ROM", "XXX"], "Destination City Name": ["ROME", "NOWHERE"],
                           "Destination Country Name": ["ITALY", "ITALY"],
                           "Destination Region Name": ["WESTERN EUROPE"] * 2, "Passengers": [9, 5]})
    respuestas = {"ROM": '{"lat": 41.9, "lon": 12.5}', "XXX": '{"lat": -33.9, "lon": 151.2}'}

    class Multi:
        def __init__(self):
            self.chat = SimpleNamespace(completions=SimpleNamespace(create=self._c))

        def _c(self, **kw):
            iata = kw["messages"][-1]["content"]
            r = next(v for k, v in respuestas.items() if k in iata)
            return SimpleNamespace(choices=[SimpleNamespace(message=SimpleNamespace(content=r))])

    out = tmp_path / "o.csv"
    acept, rech = geo.procesar(faltan, CENTROIDES, Multi(), out, dry_run=False)
    assert [a[0] for a in acept] == ["ROM"] and [r[0] for r in rech] == ["XXX"]
    df = pd.read_csv(out)
    assert list(df.columns) == ["iata", "lat", "lon", "fuente"]
    assert df.to_dict("records") == [{"iata": "ROM", "lat": 41.9, "lon": 12.5, "fuente": "ollama"}]
    # segunda pasada: ROM ya esta guardado y no se vuelve a pedir
    acept2, _ = geo.procesar(faltan, CENTROIDES, Cliente('{"lat": 1, "lon": 1}'), out, dry_run=False)
    assert "ROM" not in [a[0] for a in acept2]


def test_dry_run_no_escribe(tmp_path):
    faltan = pd.DataFrame({"Destination City": ["ROM"], "Destination City Name": ["ROME"],
                           "Destination Country Name": ["ITALY"],
                           "Destination Region Name": ["WESTERN EUROPE"], "Passengers": [9]})
    out = tmp_path / "o.csv"
    acept, _ = geo.procesar(faltan, CENTROIDES, Cliente('{"lat": 41.9, "lon": 12.5}'), out, dry_run=True)
    assert len(acept) == 1 and not out.exists()
