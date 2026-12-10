# -*- coding: utf-8 -*-
# API FastAPI para el proyecto RA de vuelos (MAD17 + Random Forest de Estrategia 1)
# Arranque:  uvicorn api:app --host 0.0.0.0 --port 8001 --reload
# MAD17.csv se busca en datasets/MAD17.csv (o en la variable MAD17_PATH)
import io
import json
import math
import os
from datetime import datetime
from pathlib import Path
from typing import List, Optional

import numpy as np
import pandas as pd
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel
from sklearn.ensemble import RandomForestClassifier
from sklearn.metrics import roc_curve
from sklearn.model_selection import train_test_split
from sklearn.preprocessing import StandardScaler

AQUI = Path(__file__).parent
SAMPLE_SIZE = 30000                      # igual que Estrategia 1 (None = dataset completo)
REGISTRO_PATH = AQUI / "registro.json"   # aqui se guardan los vuelos registrados

app = FastAPI(title="RAIA - Vuelos RA")

# ------------------------------------------------------------------
# 1. CARGA DEL DATASET (misma limpieza que Estrategia 1)
# ------------------------------------------------------------------
def buscar_csv() -> Path:
    candidatos = [
        os.environ.get("MAD17_PATH", ""),
        str(AQUI / "MAD17.csv"),
        str(AQUI.parent / "MAD17.csv"),
        str(AQUI.parent / "datasets" / "MAD17.csv"),
        "MAD17.csv",
    ]
    for c in candidatos:
        if c and Path(c).exists():
            return Path(c)
    raise FileNotFoundError("No encuentro MAD17.csv (usa la variable MAD17_PATH)")


def cargar_datos() -> pd.DataFrame:
    with open(buscar_csv(), "r", encoding="utf-8", errors="replace") as f:
        lines = f.read().splitlines()
    cleaned = [lines[0]] + [
        l[1:-1].replace('""', '"') if (l.startswith('"') and l.endswith('"')) else l
        for l in lines[1:]
    ]
    data = pd.read_csv(io.StringIO("\n".join(cleaned)), decimal=",")
    data = data.drop(columns=["Origin Airport", "Origin City Name", "Origin Country Name",
                              "Origin Region Name", "YEAR_STR"], errors="ignore")
    data["Premium_Cabin"] = (data["Cabin Class"] != "Discount Coach").astype(int)
    stops_map = {"NON-STOP": 0, "ONE-STOP": 1, "TWO-STOP": 2, "THREE-STOP": 3}
    data["Num_Stops"] = data["Itinerary"].map(stops_map)
    data["Taxes_USD"] = data["Avg. Total Fare(USD)"] - data["Avg. Base Fare(USD)"]
    return data.dropna(subset=["Num_Stops"])


data = cargar_datos()
region_cat = data["Destination Region Name"].astype("category")
airline_cat = data["Marketing Airline"].astype("category")
data["Region_Code"] = region_cat.cat.codes
data["Airline_Code"] = airline_cat.cat.codes
REGION_CODE = dict(zip(region_cat, region_cat.cat.codes))
AIRLINE_CODE = dict(zip(airline_cat, airline_cat.cat.codes))

# ------------------------------------------------------------------
# 2. ENTRENAMIENTO (Random Forest + umbral de Youden, como Estrategia 1)
# ------------------------------------------------------------------
FEATURES = ["Avg. Base Fare(USD)", "Taxes_USD", "Num_Stops", "Passengers",
            "Airline Share", "Region_Code", "Airline_Code", "Month"]
TARGET = "Premium_Cabin"

dm = data
if SAMPLE_SIZE is not None and SAMPLE_SIZE < len(data):
    dm, _ = train_test_split(data, train_size=SAMPLE_SIZE, random_state=42, stratify=data[TARGET])
X_train, X_test, y_train, y_test = train_test_split(
    dm[FEATURES], dm[TARGET], test_size=0.30, random_state=42, stratify=dm[TARGET])
scaler = StandardScaler()
X_train_s = scaler.fit_transform(X_train)
X_test_s = scaler.transform(X_test)
rf = RandomForestClassifier(n_estimators=100, criterion="entropy", max_depth=10, random_state=1)
rf.fit(X_train_s, y_train)
fpr, tpr, thr = roc_curve(y_test, rf.predict_proba(X_test_s)[:, 1])
UMBRAL = float(thr[np.argmax(tpr - fpr)])

# ------------------------------------------------------------------
# 3. COORDENADAS DE LOS DESTINOS (destinos.csv: codigo IATA de ciudad -> lat/lon)
# ------------------------------------------------------------------
coords = pd.read_csv(AQUI / "destinos.csv").set_index("iata")
ORIGEN = {"iata": "MAD", "lat": float(coords.loc["MAD", "lat"]), "lon": float(coords.loc["MAD", "lon"])}


def punto_destino(iata: str):
    if iata not in coords.index:
        raise HTTPException(status_code=404, detail=f"Destino {iata} sin coordenadas en destinos.csv")
    return float(coords.loc[iata, "lat"]), float(coords.loc[iata, "lon"])


def gran_circulo(lat1, lon1, lat2, lon2, n):
    """n puntos [lon, lat] sobre el arco de circulo maximo (mismo formato que ORS)."""
    p1, l1, p2, l2 = map(math.radians, (lat1, lon1, lat2, lon2))
    v1 = np.array([math.cos(p1) * math.cos(l1), math.cos(p1) * math.sin(l1), math.sin(p1)])
    v2 = np.array([math.cos(p2) * math.cos(l2), math.cos(p2) * math.sin(l2), math.sin(p2)])
    ang = math.acos(max(-1.0, min(1.0, float(np.dot(v1, v2)))))
    pts = []
    for i in range(n):
        t = i / (n - 1)
        if ang < 1e-9:
            v = v1
        else:
            v = (math.sin((1 - t) * ang) * v1 + math.sin(t * ang) * v2) / math.sin(ang)
        pts.append([round(math.degrees(math.atan2(v[1], v[0])), 5),
                    round(math.degrees(math.asin(max(-1, min(1, v[2])))), 5)])
    return pts, ang * 6371.0


# ------------------------------------------------------------------
# 4. MODELOS DE DATOS
# ------------------------------------------------------------------
class PeticionPrediccion(BaseModel):
    destino: str                      # codigo de ciudad, p.ej. "NYC"
    aerolinea: str                    # IATA, p.ej. "IB"
    escalas: Optional[int] = None          # si no se envia: el valor mas comun del destino
    mes: int = 7
    tarifa_base: float
    tasas: float
    pasajeros: Optional[float] = None      # si no se envia: la mediana del destino
    cuota_aerolinea: Optional[float] = None  # si no se envia: la mediana del destino


# ------------------------------------------------------------------
# 5. ENDPOINTS
# ------------------------------------------------------------------
@app.get("/estat")
def estat():
    return {"estat": "ok", "filas": int(len(data)), "umbral": UMBRAL, "origen": ORIGEN}


@app.get("/destinos")
def destinos():
    """Destinos con coordenadas y resumen del dataset (para pintar los puntos en el mapa)."""
    g = data.groupby("Destination City")
    res = []
    for iata, sub in g:
        if iata not in coords.index:
            continue
        res.append({
            "iata": iata,
            "ciudad": str(sub["Destination City Name"].iloc[0]),
            "pais": str(sub["Destination Country Name"].iloc[0]),
            "region": str(sub["Destination Region Name"].mode().iloc[0]),
            "lat": float(coords.loc[iata, "lat"]),
            "lon": float(coords.loc[iata, "lon"]),
            "pasajeros": float(sub["Passengers"].sum()),
            "pct_premium": round(float(sub["Premium_Cabin"].mean()) * 100, 1),
        })
    return res


@app.get("/destinos/{iata}")
def detalle_destino(iata: str):
    """Valores tipicos para precargar el formulario de Unity + aerolineas que vuelan alli."""
    sub = data[data["Destination City"] == iata]
    if sub.empty:
        raise HTTPException(status_code=404, detail=f"Destino {iata} no existe en MAD17")
    aer = (sub.groupby("Marketing Airline")["Passengers"].sum()
              .sort_values(ascending=False).head(8).index.tolist())
    return {
        "iata": iata,
        "ciudad": str(sub["Destination City Name"].iloc[0]),
        "aerolineas": aer,
        "tarifa_base": round(float(sub["Avg. Base Fare(USD)"].median()), 2),
        "tasas": round(float(sub["Taxes_USD"].median()), 2),
        "pasajeros": round(float(sub["Passengers"].median()), 1),
        "cuota_aerolinea": round(float(sub["Airline Share"].median()), 1),
        "escalas": int(sub["Num_Stops"].mode().iloc[0]),
    }


@app.get("/trayectoria/{iata}")
def trayectoria(iata: str, puntos: int = 40):
    lat, lon = punto_destino(iata)
    pts, km = gran_circulo(ORIGEN["lat"], ORIGEN["lon"], lat, lon, max(2, min(puntos, 200)))
    return {"origen": "MAD", "destino": iata, "km": round(km), "coordinates": pts}


@app.post("/predecir")
def predecir(p: PeticionPrediccion):
    sub = data[data["Destination City"] == p.destino]
    if sub.empty:
        raise HTTPException(status_code=404, detail=f"Destino {p.destino} no existe en MAD17")
    if p.aerolinea not in AIRLINE_CODE:
        raise HTTPException(status_code=400, detail=f"Aerolinea {p.aerolinea} desconocida")
    region = str(sub["Destination Region Name"].mode().iloc[0])
    # Valores por defecto = los tipicos del destino (los mismos que devuelve /destinos/{iata}).
    # Un valor fijo (p.ej. 20 pasajeros) no es realista para todos los destinos y sesga la prediccion.
    escalas = p.escalas if p.escalas is not None else int(sub["Num_Stops"].mode().iloc[0])
    pasajeros = p.pasajeros if p.pasajeros is not None else float(sub["Passengers"].median())
    cuota = p.cuota_aerolinea if p.cuota_aerolinea is not None else float(sub["Airline Share"].median())
    x = pd.DataFrame([[p.tarifa_base, p.tasas, escalas, pasajeros, cuota,
                       REGION_CODE[region], AIRLINE_CODE[p.aerolinea], p.mes]], columns=FEATURES)
    prob = float(rf.predict_proba(scaler.transform(x))[0, 1])
    return {"prob_premium": round(prob, 4), "umbral": round(UMBRAL, 4),
            "clase": "PREMIUM" if prob >= UMBRAL else "DISCOUNT_COACH"}


def leer_registro() -> list:
    if REGISTRO_PATH.exists():
        return json.loads(REGISTRO_PATH.read_text(encoding="utf-8"))
    return []


@app.post("/registrar")
def registrar(p: PeticionPrediccion):
    """Predice y guarda el vuelo en registro.json (el 'registra los vuelos' de la idea)."""
    r = predecir(p)
    lat, lon = punto_destino(p.destino)
    entrada = {"id": len(leer_registro()) + 1, "fecha": datetime.now().isoformat(timespec="seconds"),
               **p.model_dump(), **r, "lat": lat, "lon": lon}
    reg = leer_registro() + [entrada]
    REGISTRO_PATH.write_text(json.dumps(reg, ensure_ascii=False, indent=1), encoding="utf-8")
    return entrada


@app.get("/historial")
def historial():
    return leer_registro()


@app.delete("/historial")
def borrar_historial():
    REGISTRO_PATH.write_text("[]", encoding="utf-8")
    return {"estat": "ok"}
