# Merge into one API + one Streamlit (Unity ⇄ API ⇄ Streamlit)

Goal: a single FastAPI (`api/api.py`, port 8001) serving both Unity and one Streamlit panel (`streamlit/panel_vuelos.py`), absorbing the teammate's (Xavier) Estrategia 1 features. Xavier's original files (`api/estrategia1_FastAPI_cabinclass.py`, `streamlit/estrategia1_streamlitAPI_cabinclass.py`) stay byte-identical as reference.

## Specs

- S1. Course architecture to satisfy (assignment, verbatim): "[Unity App - Android] ⇄ [API REST - Python] ⇄ [Streamlit App]". "Unity: envia dades (imatges, coordenades, text, etc.) mitjançant peticions HTTP." "API Python: rep les dades, les processa amb IA". "Streamlit: visualitza els resultats en temps real o en diferit."
- S2. Streamlit phase (assignment, verbatim): "5. Streamlit | Panell docent amb estadístiques i control | Interfície web" and "Crear una app web per visualitzar dades, controlar el model o interactuar amb l'usuari. Exemple: un panell per ajustar paràmetres del model o veure resultats en temps real."
- S3. Integration phase (assignment, verbatim): "6. Integració | Connexió entre Unity, Python i Streamlit | Sistema complet".
- S4. Unity contract unchanged: every existing endpoint of `api/api.py` (`GET /estat`, `GET /destinos`, `GET /destinos/{iata}`, `GET /trayectoria/{iata}?puntos=`, `POST /predecir`, `POST /registrar`, `GET /historial`, `DELETE /historial`) keeps its path, request body and response keys exactly. Unity C# is not modified.
- S5. `api/api.py` gains Xavier's endpoints with the same request/response shape as in `api/estrategia1_FastAPI_cabinclass.py`: `GET /quienes_somos`, `GET /metadata`, `POST /cargar_y_entrenar` (multipart `sample_size`, optional `file`), `POST /grafico` (`tipo_grafico` in `roc_sensibilidad`, `comparativa_modelos`, `matriz_importancia`, `heatmap`, `cross_validation`). Xavier's `POST /predecir` (English `VueloRequest` body) is exposed as `POST /predecir_vuelo` because `/predecir` belongs to Unity.
- S6. One model state: the RF + Youden threshold used by Unity's `/predecir` and by `/predecir_vuelo`/`/grafico` is the same object. `POST /cargar_y_entrenar` retrains it and updates the region/airline category codes used by `/predecir` at the same time (otherwise `/predecir` breaks). The pipeline stays identical (features, 30k stratified sample, 70/30 split rs=42, StandardScaler on train, RF n_estimators=100 entropy max_depth=10 rs=1, Youden).
- S7. Single Streamlit `streamlit/panel_vuelos.py` talking only to `api/api.py` (default URL `http://127.0.0.1:8001`), with: "Quiénes somos"; statistics (Xavier's charts via `/grafico`, model comparison table); control (retrain with sample size / optional CSV via `/cargar_y_entrenar`, show AUC and threshold); prediction; registered flights (from Unity or panel) refreshed in near real time with map.
- S8. Docs (`EXPLICACION.md`, `GUIA_PASO_A_PASO.md`, `DOCUMENTACIO.md`) describe one API (8001) + one Streamlit + Unity; Xavier's files described as kept reference, not needed to run.

## Tasks

- T1 [S4, S5, S6] merge Xavier backend features into `api/api.py` + tests — route: gentle-ai-worker — commit: 45f65b0 (19 pytest passed)
- T2 [S1, S2, S3, S7] unified Streamlit panel — route: gentle-ai-worker (after T1) — commit: 719c478 (10 AppTest passed)
- T3 [S8] docs update — route: gentle-ai-worker (after T2) — commit: acd9c46

## Log

- L1 (user, original request, verbatim): "[Image #1] pide esto [Image #2] [Image #3] [Image #4] ves" — images: course "Esquema del projecte" table, "Disseny: Flux de dades i Arquitectura bàsica", "Exemples de Projecte", "Desenvolupar un projecte de RA i IA amb Python, Streamlit i Unity".
- L2 (user decision): "Fusionar en una API + un Streamlit (recomendado)" — api.py incorporates Xavier's charts/models; panel gains statistics and control; his originals untouched as reference.
- L3 (open question for the user, not in scope): assignment mentions AR Foundation; project uses Vuforia (from class PDF).
