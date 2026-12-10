# -*- coding: utf-8 -*-
# Coordenadas de los destinos que faltan en datasets/destinos.csv, pedidas a Ollama (S11).
# Mismo cliente que /xat de api.py (codigo de clase xat_ollama: cliente OpenAI -> Ollama, MODEL llama3.2).
# Uso:  python geo_ollama.py [--max 50] [--dry-run] [ruta/MAD17.csv]
#   - Resultado: datasets/destinos_ollama.csv (iata,lat,lon,fuente=ollama); api.py lo lee tras destinos.csv.
#   - Idempotente: los codigos ya presentes en destinos_ollama.csv no se vuelven a pedir.
#   - Las coordenadas de Ollama son APROXIMADAS y no verificadas: por eso van en un fichero aparte y marcadas.
import argparse
import io
import json
import math
import os
import re
from pathlib import Path

import pandas as pd
from openai import OpenAI

AQUI = Path(__file__).parent
RUTA_MAD17 = AQUI.parent / "datasets" / "MAD17.csv"
RUTA_DESTINOS = AQUI.parent / "datasets" / "destinos.csv"
RUTA_SALIDA = AQUI.parent / "datasets" / "destinos_ollama.csv"

# Mismas constantes que api.py (seccion 7)
MODEL = os.environ.get("OLLAMA_MODEL", "llama3.2")
client = OpenAI(
    base_url=os.environ.get("OLLAMA_URL", "http://127.0.0.1:11434/v1/"),
    api_key="ollama",
    timeout=120.0,
    max_retries=0
)

# Un punto se rechaza si queda a mas de UMBRAL_KM del centroide de los destinos conocidos de su region
# (Destination Region Name). Generoso a proposito: regiones como NORTH AMERICA o ASIA son enormes;
# solo busca descartar errores gruesos (otro hemisferio, signos cambiados...), no afinar.
UMBRAL_KM = 4000.0


def cargar_mad17(ruta) -> pd.DataFrame:
    """Misma lectura que faltan_destinos.py (las filas vienen entrecomilladas enteras)."""
    with open(ruta, "r", encoding="utf-8", errors="replace") as f:
        lines = f.read().splitlines()
    limpio = [lines[0]] + [l[1:-1].replace('""', '"') if (l.startswith('"') and l.endswith('"')) else l
                           for l in lines[1:]]
    return pd.read_csv(io.StringIO("\n".join(limpio)), decimal=",")


def destinos_que_faltan(d: pd.DataFrame, conocidos) -> pd.DataFrame:
    """Codigos de destino sin coordenadas, con mas pasajeros primero."""
    g = (d.groupby(["Destination City", "Destination City Name", "Destination Country Name"])["Passengers"]
           .sum().reset_index())
    reg = d.groupby("Destination City")["Destination Region Name"].agg(lambda s: s.mode().iloc[0])
    g["Destination Region Name"] = g["Destination City"].map(reg)
    g = g[~g["Destination City"].isin(set(conocidos))]
    return g.sort_values("Passengers", ascending=False).reset_index(drop=True)


def centroides_por_region(d: pd.DataFrame, destinos: pd.DataFrame) -> dict:
    """region -> (lat, lon) medio de los destinos de esa region que SI tienen coordenadas."""
    reg = d.groupby("Destination City")["Destination Region Name"].agg(lambda s: s.mode().iloc[0])
    x = destinos.assign(region=destinos["iata"].map(reg)).dropna(subset=["region"])
    m = x.groupby("region")[["lat", "lon"]].mean()
    return {r: (float(f.lat), float(f.lon)) for r, f in m.iterrows()}


def distancia_km(lat1, lon1, lat2, lon2) -> float:
    p1, p2 = math.radians(lat1), math.radians(lat2)
    a = (math.sin((p2 - p1) / 2) ** 2
         + math.cos(p1) * math.cos(p2) * math.sin(math.radians(lon2 - lon1) / 2) ** 2)
    return 2 * 6371.0 * math.asin(min(1.0, math.sqrt(a)))


def parsear_respuesta(texto):
    """Extrae (lat, lon) de la respuesta del modelo (JSON puro o incrustado en texto); None si no es valida."""
    if not texto or not isinstance(texto, str):
        return None
    for cand in [texto] + re.findall(r"\{[^{}]*\}", texto):
        try:
            j = json.loads(cand)
            if isinstance(j, dict):
                return float(j["lat"]), float(j["lon"])
        except (ValueError, KeyError, TypeError):
            continue
    return None


def validar(lat, lon, region, centroides, umbral_km=UMBRAL_KM):
    """(ok, motivo). Numerico, en rango, distinto de (0,0) y cerca de su region."""
    try:
        lat, lon = float(lat), float(lon)
    except (TypeError, ValueError):
        return False, "no numerico"
    if math.isnan(lat) or math.isnan(lon):
        return False, "no numerico"
    if not (-90 <= lat <= 90 and -180 <= lon <= 180):
        return False, "fuera de rango"
    if lat == 0 and lon == 0:
        return False, "punto (0,0)"
    c = centroides.get(region)
    if c is not None:
        km = distancia_km(lat, lon, c[0], c[1])
        if km > umbral_km:
            return False, f"a {km:.0f} km del centro de la region {region} (max {umbral_km:.0f})"
    return True, "ok"


def pedir_coordenadas(cliente, iata, ciudad, pais):
    """Pregunta a Ollama (misma llamada que /xat, sin streaming) y devuelve (lat, lon) o None."""
    pregunta = (f"Dame las coordenadas geograficas aproximadas de la ciudad con codigo IATA {iata}: "
                f"{ciudad}, {pais}. Responde SOLO con JSON estricto: {{\"lat\": numero, \"lon\": numero}}")
    r = cliente.chat.completions.create(
        model=MODEL,
        messages=[{"role": "system", "content": "Eres un servicio de geocodificacion. Respondes solo JSON."},
                  {"role": "user", "content": pregunta}],
        stream=False,
    )
    return parsear_respuesta(r.choices[0].message.content)


def procesar(faltan: pd.DataFrame, centroides, cliente, salida: Path, dry_run=False):
    """Pide, valida y guarda. Devuelve (aceptados, rechazados): listas de (iata, lat, lon|None, detalle)."""
    salida = Path(salida)
    previos = pd.read_csv(salida) if salida.exists() else pd.DataFrame(columns=["iata", "lat", "lon", "fuente"])
    hechos = set(previos["iata"])
    aceptados, rechazados = [], []
    for f in faltan.itertuples(index=False):
        iata = f[0]
        if iata in hechos:
            continue
        try:
            punto = pedir_coordenadas(cliente, iata, f[1], f[2])
        except Exception as e:  # Ollama caido, timeout...
            rechazados.append((iata, None, None, f"error de Ollama: {type(e).__name__}"))
            continue
        if punto is None:
            rechazados.append((iata, None, None, "respuesta no es JSON lat/lon"))
            continue
        ok, motivo = validar(punto[0], punto[1], f[3], centroides)
        (aceptados if ok else rechazados).append((iata, punto[0], punto[1], motivo))
    if aceptados and not dry_run:
        nuevo = pd.DataFrame([(i, la, lo, "ollama") for i, la, lo, _ in aceptados],
                             columns=["iata", "lat", "lon", "fuente"])
        pd.concat([previos, nuevo], ignore_index=True).to_csv(salida, index=False)
    return aceptados, rechazados


def main():
    ap = argparse.ArgumentParser(description="Coordenadas de destinos que faltan, via Ollama")
    ap.add_argument("mad17", nargs="?", default=str(RUTA_MAD17))
    ap.add_argument("--max", type=int, default=50, help="maximo de destinos a pedir (los de mas pasajeros)")
    ap.add_argument("--dry-run", action="store_true", help="no escribe destinos_ollama.csv")
    a = ap.parse_args()

    d = cargar_mad17(a.mad17)
    destinos = pd.read_csv(RUTA_DESTINOS)
    previos = set(pd.read_csv(RUTA_SALIDA)["iata"]) if RUTA_SALIDA.exists() else set()
    faltan = destinos_que_faltan(d, set(destinos["iata"]) | previos)
    print(f"{len(faltan)} destinos sin coordenadas (ni en destinos.csv ni en destinos_ollama.csv); pido {min(a.max, len(faltan))}")
    acept, rech = procesar(faltan.head(a.max), centroides_por_region(d, destinos), client, RUTA_SALIDA, a.dry_run)
    print(f"\nACEPTADOS: {len(acept)}" + (" (dry-run, no guardados)" if a.dry_run else ""))
    for i, la, lo, _ in acept:
        print(f"  {i}  {la:.4f}, {lo:.4f}")
    print(f"RECHAZADOS: {len(rech)}")
    for i, la, lo, m in rech:
        print(f"  {i}  {'' if la is None else f'{la}, {lo}'}  -> {m}")


if __name__ == "__main__":
    main()
