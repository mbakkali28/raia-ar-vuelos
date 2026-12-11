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

## Specs (round 2)

- S9. Cleanup (user decisions L5-L8): delete `api/estrategia1_FastAPI_cabinclass.py` and `streamlit/estrategia1_streamlitAPI_cabinclass.py`; move `api/destinos.csv` to `datasets/destinos.csv` (still tracked; update api.py, faltan_destinos.py, tests); `docs/` and `odd/` untracked and in .gitignore (stay on disk); docs updated (Vuforia is correct per course "Tutorial 2. Aplicacio de Realitat Augmentada amb Vuforia").
- S10. Ollama assistant following course code `RAIA/streamlit/xat_ollama/api.py` and `app.py`: `POST /xat` in api/api.py (OpenAI client, base_url http://127.0.0.1:11434/v1/, api_key "ollama", MODEL "llama3.2", Missatge/EntradaXat models, returns {"resposta"}, 502 when Ollama fails), with flight/prediction context in the system prompt; Streamlit chat page like course app.py; Unity client calling /xat (course XatIA pattern).
- S11. Ollama for destinations: for Destination City codes missing from datasets/destinos.csv, ask Ollama (same client) for lat/lon; validate (numeric, in range); store in a separate file flagged as source "ollama"; destinos.csv always wins; API exposes the source.

## Tasks (round 2)

- T4 [S9] cleanup — pending
- T5 [S10] /xat endpoint + Streamlit chat page + tests (Ollama mocked) — pending
- T6 [S10] Unity /xat client — pending
- T7 [S11] Ollama destination coordinates — pending

## Log (round 2)

- L4 (user): "es cin vufrio lo se pqiruq olo pide [Tutorial 2 Vuforia] ... habiamso epsando apra al tracuon deel destino en vez de ser un .csv que lo haga una ia local en ollama ... recuerda suar codigo de la asignatrua en la amyor parte vale."
- L5 (user): delete Xavier's originals ("Borrarlos"). L6: "y destino.csv muevelo a dataset no mejor". L7: "los docs no lo subas". L8: "no suba al git y ya" (odd/ too).
- L9 (user): "haber si tiene unmkero ejemplo apra su uso ahzlo epro yo ahbao epsnado en los destinos abe sepro nose mira en mi crpeta raia aho tien tood el codigo de al sginautay copdigo que sue yo y hazlo con eos yamben revsia el rpoeyeto apra versi usa eso prinoapmente y sino cambialo arpa que use eso sabes, asi tenemso tod con codigod e al sgiantura."
- L10 (explorer): project already follows course idioms (FastAPI/Pydantic, sklearn, Streamlit+requests, UnityWebRequest+Newtonsoft per course GetRequest/PostRequest.cs, PlayerPrefs, MapaMetro, Vuforia). Main gap: no Ollama integration.

## Specs (round 3)

- S12. The /xat assistant only talks about the project's flights (MAD17 flights from Madrid, destinations, airlines, fares, the Premium/Discount Coach prediction, the model and the app). Any other topic is declined with a short fixed refusal that redirects to flights. User words (verbatim): "lo del asigtente solo queiro que habel de lo vuelos nada ams sabes tipo este capado apr aoslo lo el proyecto."

## Tasks (round 3)

- T9 [S12] restrict /xat to project topics — pending

## Log (round 3)

- L11 (user): "lo del asigtente solo queiro que habel de lo vuelos nada ams sabes tipo este capado apr aoslo lo el proyecto."
