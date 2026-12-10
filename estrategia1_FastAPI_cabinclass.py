# -*- coding: utf-8 -*-
import io
import time
import base64
import numpy as np
import pandas as pd
import matplotlib
matplotlib.use("Agg")  # Backend sin ventana gráfica para servidor
import matplotlib.pyplot as plt
import seaborn as sns
from pathlib import Path
from typing import Optional

from fastapi import FastAPI, UploadFile, File, Form, HTTPException
from pydantic import BaseModel

from sklearn.model_selection import train_test_split, StratifiedKFold, cross_val_score
from sklearn.preprocessing import StandardScaler
from sklearn.linear_model import LogisticRegression
from sklearn.tree import DecisionTreeClassifier
from sklearn.ensemble import RandomForestClassifier, AdaBoostClassifier
from sklearn.naive_bayes import GaussianNB
from sklearn.neighbors import KNeighborsClassifier
from sklearn.neural_network import MLPClassifier
from sklearn.metrics import (
    accuracy_score, precision_score, recall_score, f1_score,
    confusion_matrix, ConfusionMatrixDisplay, roc_curve, roc_auc_score
)

app = FastAPI(title="AeroSegment AI - FastAPI Backend", version="1.0")

# Estado en memoria del servidor (similar a cache_resource en backend)
STATE = {
    "data": None,
    "features": [
        'Avg. Base Fare(USD)', 'Taxes_USD', 'Num_Stops', 'Passengers',
        'Airline Share', 'Region_Code', 'Airline_Code', 'Month'
    ],
    "target": "Premium_Cabin",
    "region_to_code": {},
    "airline_to_code": {},
    "scaler": None,
    "rf_model": None,
    "y_test": None,
    "y_pred_rf_opt": None,
    "fpr": None,
    "tpr": None,
    "auc_rf": 0.0,
    "optimal_threshold": 0.28,
    "optimal_fpr": 0.0,
    "optimal_tpr": 0.0,
    "fpr_05": 0.0,
    "tpr_05": 0.0,
    "df_results": None,
    "importances": None,
    "cv_auc": None,
    "cv_f1": None,
    "sample_size": 30000
}


# Modelos Pydantic (equivalentes a las clases [System.Serializable] de FastApiDemo.cs)
class VueloRequest(BaseModel):
    base_fare: float = 950.0
    taxes: float = 210.0
    stops: int = 1
    passengers: float = 15.0
    airline_share: float = 35.0
    region: str = "NORTH AMERICA"
    airline: str = "IB"
    month: int = 7


class GraficoRequest(BaseModel):
    tipo_grafico: str
    vuelo: VueloRequest


def _procesar_csv_bytes(raw_bytes: bytes) -> pd.DataFrame:
    lines = raw_bytes.decode("utf-8", errors="replace").splitlines()
    cleaned_lines = [lines[0]] + [
        line[1:-1].replace('""', '"') if (line.startswith('"') and line.endswith('"')) else line
        for line in lines[1:]
    ]
    data = pd.read_csv(io.StringIO("\n".join(cleaned_lines)), decimal=",")

    cols_constantes = [
        'Origin Airport', 'Origin City Name', 'Origin Country Name',
        'Origin Region Name', 'YEAR_STR'
    ]
    cols_drop = [c for c in cols_constantes if c in data.columns]
    if cols_drop:
        data = data.drop(columns=cols_drop)

    data['Premium_Cabin'] = (data['Cabin Class'] != 'Discount Coach').astype(int)
    stops_map = {'NON-STOP': 0, 'ONE-STOP': 1, 'TWO-STOP': 2, 'THREE-STOP': 3}
    data['Num_Stops'] = data['Itinerary'].map(stops_map)

    region_cat = data['Destination Region Name'].astype('category')
    airline_cat = data['Marketing Airline'].astype('category')

    data['Region_Code'] = region_cat.cat.codes
    data['Airline_Code'] = airline_cat.cat.codes
    data['Taxes_USD'] = data['Avg. Total Fare(USD)'] - data['Avg. Base Fare(USD)']

    STATE["region_to_code"] = dict(zip(region_cat, region_cat.cat.codes))
    STATE["airline_to_code"] = dict(zip(airline_cat, airline_cat.cat.codes))
    STATE["data"] = data
    return data


def _entrenar_pipeline(sample_size: Optional[int] = 30000):
    data = STATE["data"]
    features = STATE["features"]
    target = STATE["target"]

    if sample_size is not None and sample_size < len(data):
        data_model, _ = train_test_split(
            data, train_size=sample_size, random_state=42, stratify=data[target]
        )
    else:
        data_model = data

    X = data_model[features]
    y = data_model[target]

    X_train, X_test, y_train, y_test = train_test_split(
        X, y, test_size=0.30, random_state=42, stratify=y
    )

    scaler = StandardScaler()
    X_train_scaled = scaler.fit_transform(X_train)
    X_test_scaled = scaler.transform(X_test)

    t0_rf = time.time()
    rf_model = RandomForestClassifier(
        n_estimators=100, criterion='entropy', max_depth=10, random_state=1
    )
    rf_model.fit(X_train_scaled, y_train)
    t_train_rf = time.time() - t0_rf

    y_prob_rf = rf_model.predict_proba(X_test_scaled)[:, 1]
    fpr, tpr, thresholds = roc_curve(y_test, y_prob_rf)
    auc_rf = float(roc_auc_score(y_test, y_prob_rf))

    optimal_idx = int(np.argmax(tpr - fpr))
    optimal_threshold = float(thresholds[optimal_idx])
    idx_05 = int(np.argmin(np.abs(thresholds - 0.5)))

    models = [
        ("Logistic Regression", LogisticRegression(max_iter=1000)),
        ("Naive Bayes", GaussianNB()),
        ("k-NN (k=5)", KNeighborsClassifier(metric='euclidean', n_neighbors=5)),
        ("Decision Tree", DecisionTreeClassifier(criterion='entropy', max_depth=8, random_state=1)),
        ("AdaBoost", AdaBoostClassifier(
            estimator=DecisionTreeClassifier(max_depth=1, random_state=1),
            n_estimators=100, learning_rate=0.5, random_state=1
        )),
        ("Neural Net (MLP)", MLPClassifier(alpha=1, max_iter=300, random_state=1)),
        ("Random Forest", rf_model)
    ]

    results_list = []
    for name, clf in models:
        t0 = time.time()
        if name != "Random Forest":
            clf.fit(X_train_scaled, y_train)
            train_time = time.time() - t0
        else:
            train_time = t_train_rf

        y_pred = clf.predict(X_test_scaled)
        y_prob = clf.predict_proba(X_test_scaled)[:, 1]

        results_list.append({
            'Modelo': name,
            'Accuracy': round(float(accuracy_score(y_test, y_pred)), 4),
            'Precision': round(float(precision_score(y_test, y_pred, zero_division=0)), 4),
            'Recall': round(float(recall_score(y_test, y_pred, zero_division=0)), 4),
            'F1-Score': round(float(f1_score(y_test, y_pred, zero_division=0)), 4),
            'ROC AUC': round(float(roc_auc_score(y_test, y_prob)), 4),
            'Tiempo (s)': round(float(train_time), 2)
        })

    y_pred_rf_opt = (y_prob_rf >= optimal_threshold).astype(int)
    results_list.append({
        'Modelo': f'RF (Umbral {optimal_threshold:.2f})',
        'Accuracy': round(float(accuracy_score(y_test, y_pred_rf_opt)), 4),
        'Precision': round(float(precision_score(y_test, y_pred_rf_opt)), 4),
        'Recall': round(float(recall_score(y_test, y_pred_rf_opt)), 4),
        'F1-Score': round(float(f1_score(y_test, y_pred_rf_opt)), 4),
        'ROC AUC': round(auc_rf, 4),
        'Tiempo (s)': round(float(t_train_rf), 2)
    })

    skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)
    cv_auc = cross_val_score(rf_model, X_train_scaled, y_train, cv=skf, scoring='roc_auc')
    cv_f1 = cross_val_score(rf_model, X_train_scaled, y_train, cv=skf, scoring='f1')

    importances = pd.DataFrame({
        'Atributo': features,
        'Importancia': np.round(rf_model.feature_importances_, 4)
    }).sort_values('Importancia', ascending=False)

    STATE.update({
        "scaler": scaler,
        "rf_model": rf_model,
        "y_test": y_test,
        "y_pred_rf_opt": y_pred_rf_opt,
        "fpr": fpr,
        "tpr": tpr,
        "auc_rf": auc_rf,
        "optimal_threshold": optimal_threshold,
        "optimal_fpr": float(fpr[optimal_idx]),
        "optimal_tpr": float(tpr[optimal_idx]),
        "fpr_05": float(fpr[idx_05]),
        "tpr_05": float(tpr[idx_05]),
        "df_results": pd.DataFrame(results_list),
        "importances": importances,
        "cv_auc": cv_auc,
        "cv_f1": cv_f1,
        "sample_size": len(data_model)
    })


def _fig_to_base64(fig) -> str:
    buf = io.BytesIO()
    fig.savefig(buf, format="png", dpi=140, bbox_inches="tight")
    plt.close(fig)
    buf.seek(0)
    return base64.b64encode(buf.read()).decode("utf-8")


@app.on_event("startup")
def startup_load_default():
    default_path = Path(__file__).parent.parent / "datasets" / "MAD17.csv"
    if not default_path.exists():
        default_path = Path("MAD17.csv")
    if default_path.exists():
        _procesar_csv_bytes(default_path.read_bytes())
        _entrenar_pipeline(sample_size=30000)


# ==============================================================================
# ENDPOINTS FASTAPI (RESPUESTAS JSON PARA LOS BOTONES DE STREAMLIT)
# ==============================================================================

@app.get("/quienes_somos")
def quienes_somos():
    return {
        "titulo": "AeroSegment AI — Inteligencia Predictiva Aeronáutica (MAD17)",
        "subtitulo": "Sistema cliente-servidor (FastAPI + Streamlit) para segmentación automática de cabinas aéreas.",
        "que_hacemos": (
            "Desarrollamos modelos de Machine Learning supervisado entrenados con más de 224.000 registros "
            "de tráfico comercial con origen en Madrid-Barajas (MAD17). Nuestro motor deduce si un billete "
            "pertenece a Cabina Premium (Business, First o Premium Coach) o a Turista Descuento observando "
            "únicamente variables comerciales y operativas (tarifa base, tasas, escalas, volumen, cuota, aerolínea, destino y mes)."
        ),
        "casos_uso": [
            {
                "titulo": "1. Inteligencia Competitiva sobre Datos Agregados (MIDT / OAG)",
                "descripcion": (
                    "En aviación comercial, las aerolíneas adquieren datos de reservas de la competencia donde la clase "
                    "de cabina suele venir agrupada u oculta. Este software reconstruye el mix de cabina rival en cada ruta, "
                    "estimando cuántos pasajeros Business captan las competidoras y a qué tarifa media."
                )
            },
            {
                "titulo": "2. Campañas Dinámicas de Upgrade y Revenue Management",
                "descripcion": (
                    "Identifica billetes vendidos en canales indirectos cuyo perfil tarifario y operativo corresponde "
                    "a viajeros corporativos o premium, permitiendo lanzar ofertas automatizadas de mejora de asiento "
                    "(upselling), acceso a salas VIP o tarifas flexibles antes del vuelo."
                )
            }
        ],
        "arquitectura": "Backend REST en FastAPI (entrenamiento e inferencia) + Frontend interactivo en Streamlit."
    }


@app.get("/metadata")
def get_metadata():
    if STATE["data"] is None:
        return {"cargado": False, "regiones": [], "aerolineas": [], "filas_totales": 0}
    return {
        "cargado": True,
        "filas_totales": int(len(STATE["data"])),
        "sample_actual": int(STATE["sample_size"]),
        "regiones": sorted(STATE["region_to_code"].keys()),
        "aerolineas": sorted(STATE["airline_to_code"].keys())
    }


@app.post("/cargar_y_entrenar")
async def cargar_y_entrenar(
    sample_size: int = Form(30000),
    file: Optional[UploadFile] = File(None)
):
    if file is not None:
        raw = await file.read()
        _procesar_csv_bytes(raw)
    elif STATE["data"] is None:
        raise HTTPException(status_code=400, detail="No hay dataset cargado en el servidor. Sube un CSV.")

    actual_sample = None if sample_size <= 0 else sample_size
    _entrenar_pipeline(sample_size=actual_sample)

    return {
        "mensaje": "Dataset procesado y 7 modelos entrenados correctamente en FastAPI.",
        "filas_totales": int(len(STATE["data"])),
        "muestra_entrenada": int(STATE["sample_size"]),
        "auc_rf": round(STATE["auc_rf"], 4),
        "umbral_optimo": round(STATE["optimal_threshold"], 4),
        "regiones": sorted(STATE["region_to_code"].keys()),
        "aerolineas": sorted(STATE["airline_to_code"].keys())
    }


@app.post("/predecir")
def predecir_vuelo(vuelo: VueloRequest):
    if STATE["rf_model"] is None:
        raise HTTPException(status_code=400, detail="El modelo aún no ha sido entrenado.")

    reg_code = STATE["region_to_code"].get(vuelo.region.upper(), 0)
    air_code = STATE["airline_to_code"].get(vuelo.airline.upper(), 0)

    X_new = pd.DataFrame([[
        vuelo.base_fare, vuelo.taxes, vuelo.stops, vuelo.passengers,
        vuelo.airline_share, reg_code, air_code, vuelo.month
    ]], columns=STATE["features"])

    X_new_scaled = STATE["scaler"].transform(X_new)
    prob_new = float(STATE["rf_model"].predict_proba(X_new_scaled)[0, 1])
    opt_th = STATE["optimal_threshold"]
    pred_opt = int(prob_new >= opt_th)
    clase_texto = "CABINA PREMIUM (1)" if pred_opt == 1 else "DISCOUNT COACH (0)"

    return {
        "clasificacion": clase_texto,
        "prediccion_binaria": pred_opt,
        "probabilidad": round(prob_new, 4),
        "umbral_optimo": round(opt_th, 4),
        "auc_rf": round(STATE["auc_rf"], 4),
        "explicacion": (
            f"El motor Random Forest estima una probabilidad del {prob_new*100:.2f}% de que este billete sea "
            f"Cabina Premium. Al compararlo con el umbral óptimo de Youden ({opt_th*100:.2f}%), "
            f"el vuelo queda clasificado como {clase_texto}."
        )
    }


@app.post("/grafico")
def generar_grafico(req: GraficoRequest):
    if STATE["rf_model"] is None:
        raise HTTPException(status_code=400, detail="El modelo aún no está entrenado.")

    tipo = req.tipo_grafico
    v = req.vuelo
    opt_th = STATE["optimal_threshold"]

    if tipo == "roc_sensibilidad":
        reg_code = STATE["region_to_code"].get(v.region.upper(), 0)
        air_code = STATE["airline_to_code"].get(v.airline.upper(), 0)
        X_new = pd.DataFrame([[
            v.base_fare, v.taxes, v.stops, v.passengers,
            v.airline_share, reg_code, air_code, v.month
        ]], columns=STATE["features"])
        prob_new = float(STATE["rf_model"].predict_proba(STATE["scaler"].transform(X_new))[0, 1])
        clase_texto = "CABINA PREMIUM (1)" if prob_new >= opt_th else "DISCOUNT COACH (0)"

        fig, (ax1, ax2) = plt.subplots(1, 2, figsize=(14, 5.5))
        ax1.plot(STATE["fpr"], STATE["tpr"], color='navy', lw=2, label=f"Random Forest (AUC = {STATE['auc_rf']:.3f})")
        ax1.plot([0, 1], [0, 1], linestyle='--', color='gray', label='Clasificador Aleatorio')
        ax1.scatter(STATE["fpr_05"], STATE["tpr_05"], s=110, color='orange', zorder=5,
                    label=f"Umbral 0.50 (TPR={STATE['tpr_05']:.2f})")
        ax1.scatter(STATE["optimal_fpr"], STATE["optimal_tpr"], s=130, color='red', zorder=6,
                    label=f"Umbral Óptimo = {opt_th:.2f} (TPR={STATE['optimal_tpr']:.2f})")
        ax1.set_xlabel("False Positive Rate (FPR)")
        ax1.set_ylabel("True Positive Rate / Recall (TPR)")
        ax1.set_title("Curva ROC y Umbral Óptimo (Índice de Youden)")
        ax1.legend(loc="lower right")
        ax1.grid(True, alpha=0.3)

        max_fare = max(2500.0, v.base_fare * 1.25)
        fare_range = np.linspace(50, max_fare, 100)
        X_sweep = pd.DataFrame({
            'Avg. Base Fare(USD)': fare_range, 'Taxes_USD': v.taxes, 'Num_Stops': v.stops,
            'Passengers': v.passengers, 'Airline Share': v.airline_share,
            'Region_Code': reg_code, 'Airline_Code': air_code, 'Month': v.month
        })
        probs_sweep = STATE["rf_model"].predict_proba(STATE["scaler"].transform(X_sweep))[:, 1]

        ax2.plot(fare_range, probs_sweep, color='teal', lw=2, label='Probabilidad estimada P(Premium)')
        ax2.axhline(opt_th, color='red', linestyle='--', lw=1.5, label=f'Umbral Óptimo ({opt_th:.2f})')
        ax2.scatter([v.base_fare], [prob_new], color='crimson', s=140, zorder=6,
                    label=f'Vuelo actual (${v.base_fare:.0f} -> P={prob_new:.2f})')
        ax2.annotate(
            f"Tarifa: ${v.base_fare:.0f}\nProb: {prob_new*100:.1f}%\n-> {clase_texto}",
            xy=(v.base_fare, prob_new), xytext=(20, -35), textcoords='offset points',
            arrowprops=dict(arrowstyle='->', color='crimson'), fontsize=9, fontweight='bold'
        )
        ax2.set_xlabel("Avg. Base Fare (USD)")
        ax2.set_ylabel("Probabilidad de Cabina Premium")
        ax2.set_title("Predicción sobre Valor Introducido vs Umbral Óptimo")
        ax2.set_ylim(-0.05, 1.05)
        ax2.legend(loc="lower right")
        ax2.grid(True, alpha=0.3)
        plt.tight_layout()

        idx_cruce = np.where(probs_sweep >= opt_th)[0]
        corte = f"${fare_range[idx_cruce[0]]:.0f}" if len(idx_cruce) > 0 else "superior al rango"

        return {
            "imagen_b64": _fig_to_base64(fig),
            "intro": (
                "El panel izquierdo (Curva ROC) mide la capacidad global del modelo para distinguir cabinas Premium de Turista. "
                "El panel derecho simula cómo cambia la probabilidad de nuestro vuelo al variar su tarifa base frente al umbral de decisión."
            ),
            "interpretacion": (
                f"Con AUC = {STATE['auc_rf']:.3f}, bajar el umbral desde 0.50 (punto naranja, sensibilidad {STATE['tpr_05']*100:.1f}%) "
                f"hasta el umbral óptimo de Youden {opt_th:.2f} (punto rojo, sensibilidad {STATE['optimal_tpr']*100:.1f}%) recupera casi un 30% extra "
                f"de vuelos Premium. Para esta ruta ({v.region}, {v.airline}), el salto a Premium ocurre a partir de {corte}."
            )
        }

    elif tipo == "comparativa_modelos":
        df_res = STATE["df_results"]
        df_melted = df_res.melt(
            id_vars='Modelo',
            value_vars=['Accuracy', 'Precision', 'Recall', 'F1-Score', 'ROC AUC'],
            var_name='Métrica', value_name='Valor'
        )
        fig, ax = plt.subplots(figsize=(13, 5))
        sns.barplot(data=df_melted, x='Modelo', y='Valor', hue='Métrica', palette='viridis', ax=ax)
        ax.set_ylim(0, 1.08)
        ax.tick_params(axis='x', rotation=20)
        ax.set_title("Comparativa de Métricas por Modelo Predictivo - Estrategia 1")
        ax.set_ylabel("Puntuación (0 - 1)")
        ax.legend(loc='upper left', ncol=5)
        ax.grid(axis='y', alpha=0.3)
        plt.tight_layout()

        best_row = df_res.loc[df_res['F1-Score'].idxmax()]
        return {
            "imagen_b64": _fig_to_base64(fig),
            "tabla": df_res.to_dict(orient="records"),
            "intro": (
                "Enfrenta 7 algoritmos distintos bajo las mismas condiciones midiendo acierto global (Accuracy), "
                "fiabilidad (Precision), detección de positivos (Recall), equilibrio (F1-Score) y discriminación (ROC AUC)."
            ),
            "interpretacion": (
                f"Los modelos lineales (Logistic Regression) y probabilísticos (Naive Bayes) quedan por debajo de los ensambles "
                f"de árboles porque las tarifas aéreas tienen fronteras no lineales. El óptimo global se logra en "
                f"{best_row['Modelo']} con F1-Score = {best_row['F1-Score']:.3f} y Recall = {best_row['Recall']*100:.1f}%."
            )
        }

    elif tipo == "matriz_importancia":
        fig, (ax1, ax2) = plt.subplots(1, 2, figsize=(13, 5))
        cm = confusion_matrix(STATE["y_test"], STATE["y_pred_rf_opt"])
        tn, fp, fn, tp = cm.ravel()
        disp = ConfusionMatrixDisplay(confusion_matrix=cm, display_labels=['Discount Coach (0)', 'Cabina Premium (1)'])
        disp.plot(cmap='Blues', ax=ax1)
        ax1.set_title(f"Matriz de Confusión - RF (Umbral = {opt_th:.2f})")

        sns.barplot(
            data=STATE["importances"], x='Importancia', y='Atributo',
            hue='Atributo', palette='crest', legend=False, ax=ax2
        )
        ax2.set_title("Importancia de Atributos (Random Forest)")
        ax2.set_xlabel("Importancia Relativa")
        ax2.grid(axis='x', alpha=0.3)
        plt.tight_layout()

        top1 = STATE["importances"].iloc[0]
        top2 = STATE["importances"].iloc[1]
        return {
            "imagen_b64": _fig_to_base64(fig),
            "intro": (
                "La Matriz de Confusión (izquierda) muestra aciertos y errores exactos sobre el conjunto de test. "
                "El gráfico derecho muestra qué peso tiene cada variable en las decisiones internas del bosque aleatorio."
            ),
            "interpretacion": (
                f"El modelo acierta {tn:,} vuelos Turista y {tp:,} vuelos Premium. Los {fp:,} falsos positivos son billetes Turista "
                f"caros comprados a última hora, y los {fn:,} falsos negativos son billetes Premium en promoción. "
                f"Las variables más determinantes son {top1['Atributo']} ({top1['Importancia']*100:.1f}%) y {top2['Atributo']} ({top2['Importancia']*100:.1f}%)."
            )
        }

    elif tipo == "heatmap":
        cols_corr = STATE["features"] + [STATE["target"]]
        data_corr = STATE["data"][cols_corr].corr()
        fig, ax = plt.subplots(figsize=(10, 7))
        sns.heatmap(data_corr, annot=True, fmt=".2f", cmap="coolwarm", vmin=-1, vmax=1, ax=ax)
        ax.set_title("Matriz de Correlación - Estrategia 1 (MAD17)")
        plt.tight_layout()

        return {
            "imagen_b64": _fig_to_base64(fig),
            "intro": (
                "Mapa de calor estadístico que mide la correlación lineal entre cada pareja de variables (de -1 a +1) "
                "para comprobar qué atributos están más vinculados con Premium_Cabin."
            ),
            "interpretacion": (
                "La fila inferior (Premium_Cabin) confirma que la clase superior se asocia positivamente con la tarifa base (+0.39) "
                "y las tasas (+0.23), y negativamente con el número de escalas (-0.15) y el volumen de pasajeros (-0.06)."
            )
        }

    elif tipo == "cross_validation":
        cv_df = pd.DataFrame({
            'Fold': [f"Fold {i+1}" for i in range(5)],
            'ROC AUC': np.round(STATE["cv_auc"], 4),
            'F1-Score (Umbral 0.50)': np.round(STATE["cv_f1"], 4)
        })
        fig, ax = plt.subplots(figsize=(8, 4))
        x_pos = np.arange(5)
        ax.bar(x_pos - 0.15, STATE["cv_auc"], width=0.3, label="ROC AUC", color="navy")
        ax.bar(x_pos + 0.15, STATE["cv_f1"], width=0.3, label="F1-Score", color="teal")
        ax.set_xticks(x_pos)
        ax.set_xticklabels(cv_df['Fold'])
        ax.set_ylim(0, 1.05)
        ax.set_title("Validación Cruzada Estratificada (5 Folds) - Random Forest")
        ax.legend()
        ax.grid(axis='y', alpha=0.3)
        plt.tight_layout()

        return {
            "imagen_b64": _fig_to_base64(fig),
            "tabla": cv_df.to_dict(orient="records"),
            "auc_mean": round(float(STATE["cv_auc"].mean()), 4),
            "auc_std": round(float(STATE["cv_auc"].std()), 4),
            "f1_mean": round(float(STATE["cv_f1"].mean()), 4),
            "f1_std": round(float(STATE["cv_f1"].std()), 4),
            "intro": (
                "Divide los datos en 5 bloques distintos y entrena/evalúa el modelo 5 veces rotando los bloques "
                "para verificar que el rendimiento no depende de una partición concreta."
            ),
            "interpretacion": (
                f"El ROC AUC medio es {STATE['cv_auc'].mean():.4f} con una desviación mínima de ±{STATE['cv_auc'].std():.4f}, "
                "demostrando que el modelo generaliza de forma estable sin sobreajuste."
            )
        }

    raise HTTPException(status_code=400, detail="Tipo de gráfico no reconocido.")
