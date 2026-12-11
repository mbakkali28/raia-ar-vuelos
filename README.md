# AR + AI Flights from Madrid

Course project for **RAIA (UPC)**. An augmented-reality app that shows flights departing from Madrid
(MAD) on a 3D map anchored to an image target, with an ML delay predictor and a local LLM assistant.

## Architecture

```
Unity (AR, Vuforia)  <-->  FastAPI (api/)  <-->  Streamlit panel (streamlit/)
                              |
                              +--> Ollama (local LLM assistant, llama3.2)
```

- **Unity** shows destinations, predictions and the chat inside the AR scene.
- **FastAPI** serves the flight data, the delay model, the registered-flights history and the `/xat` assistant.
- **Streamlit** is the web dashboard / control panel over the same API.

## Layout

- `api/` – FastAPI app, model code, geocoding helper (`geo_ollama.py`), tests
- `streamlit/` – dashboard (`panel_vuelos.py`) and tests
- `datasets/` – destination coordinates (`destinos.csv`, `destinos_ollama.csv`)
- `unity/` – Unity 6 project (scene `VuelosAR`)
- `docs/`, `odd/` – design documents and specs

## Getting started

### 1. Prerequisites

- **Git + Git LFS** – run `git lfs install` *before* cloning. Without LFS the Vuforia package
  (`unity/Packages/com.ptc.vuforia.engine-11.4.4.tgz`) downloads as a pointer file and Unity cannot open the project.
- **Python 3.12** and [uv](https://docs.astral.sh/uv/) (or plain pip).
- **Ollama** with `ollama pull llama3.2` (only needed for the assistant).
- **Unity 6000.6.11f1** with *Android Build Support* (OpenJDK, SDK & NDK).
- A **Vuforia developer license key**.

### 2. Clone and add the dataset

```bash
git lfs install
git clone https://github.com/mbakkali28/raia-ar-vuelos.git && cd raia-ar-vuelos
```

Copy the course `MAD17.csv` into `datasets/` (not included in the repo; or set `MAD17_PATH`).

### 3. Python environment

```bash
uv venv -p 3.12 .venv && uv pip install -p .venv -r api/requirements.txt
# pip alternative:
python -m venv .venv && .venv/bin/pip install -r api/requirements.txt
```

On Windows use `.venv\Scripts\...` instead of `.venv/bin/...`.

### 4. Run the API

```bash
cd api && ../.venv/bin/uvicorn api:app --host 0.0.0.0 --port 8001
```

Training takes ~20 s. Check http://127.0.0.1:8001/estat or http://127.0.0.1:8001/docs.

Optional: dashboard `cd streamlit && ../.venv/bin/streamlit run panel_vuelos.py` (http://localhost:8501);
assistant `ollama serve`.

### 5. Unity

1. Unity Hub → Add → project from disk → `unity/`. The first import is slow (`Library/` is regenerated, not in the repo).
2. Set **your own** key in *Vuforia Engine → Configuration*. `VuforiaConfiguration.asset` is git-ignored: never commit it.
3. Scenes: `VuelosAR` (AR with camera, first in build) and `Vuelos` (no camera, for PC testing).

### 6. Android build

File → Build Profiles → Android → Switch Platform. Player Settings are already set (min API 29, IL2CPP, ARM64;
Vuforia requires API 29+). Build from **Windows or macOS**: Vuforia's editor build step fails on Linux
(`DllNotFoundException VuforiaEngine.dll`). Enable USB debugging on the phone and use *Build And Run*.

### 7. Connect the phone to the API

- **Wi‑Fi:** same network as the PC; type `http://<PC_IP>:8001` in the app's "URL API" field and press Enter
  (saved in PlayerPrefs). Open port 8001 in the firewall.
- **USB:** `adb reverse tcp:8001 tcp:8001` and keep the default `http://127.0.0.1:8001`.

Then point the camera at `RAIA_target.png` (print it or show it on a screen).

### 8. Tests

```bash
.venv/bin/python -m pytest api/tests
.venv/bin/python -m pytest streamlit/tests   # API running on port 8001
```

Unity PlayMode tests: Test Runner window (API on port 8001).

### Troubleshooting

- Vuforia package missing / project won't open → Git LFS was not installed; run `git lfs install && git lfs pull`.
- Phone can't connect → check same network, PC IP and firewall (port 8001).
- Assistant returns 502 → Ollama is not running or `llama3.2` is not pulled.

## Data

- `datasets/MAD17.csv` is **not included** (course dataset). Place it in `datasets/` (or set `MAD17_PATH`).
- Destination coordinates come partly from [GeoNames](https://www.geonames.org/) `cities15000`
  (CC BY 4.0). Some approximate ones were proposed by a local LLM (`datasets/destinos_ollama.csv`)
  and are not authoritative.
