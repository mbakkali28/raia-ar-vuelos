# -*- coding: utf-8 -*-
# Lista los codigos "Destination City" del MAD17 que NO estan en datasets/destinos.csv (mas pasajeros primero).
# Uso:  python faltan_destinos.py [ruta/MAD17.csv]   (por defecto ../datasets/MAD17.csv)
import io
import sys
from pathlib import Path

import pandas as pd

AQUI = Path(__file__).parent
ruta = sys.argv[1] if len(sys.argv) > 1 else str(AQUI.parent / "datasets" / "MAD17.csv")
with open(ruta, "r", encoding="utf-8", errors="replace") as f:
    lines = f.read().splitlines()
limpio = [lines[0]] + [l[1:-1].replace('""', '"') if (l.startswith('"') and l.endswith('"')) else l
                       for l in lines[1:]]
d = pd.read_csv(io.StringIO("\n".join(limpio)), decimal=",")
conocidos = set(pd.read_csv(AQUI.parent / "datasets" / "destinos.csv")["iata"])
g = (d.groupby(["Destination City", "Destination City Name", "Destination Country Name"])["Passengers"]
       .sum().reset_index().sort_values("Passengers", ascending=False))
falta = g[~g["Destination City"].isin(conocidos)]
print(f"{g['Destination City'].nunique()} destinos en el CSV, {len(falta)} sin coordenadas")
print(falta.to_string(index=False))
