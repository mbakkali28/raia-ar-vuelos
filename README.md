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

## Running

```bash
python -m venv .venv && source .venv/bin/activate
uv pip install -r api/requirements.txt
ollama pull llama3.2

(cd api && uvicorn api:app --port 8001)   # API
streamlit run streamlit/panel_vuelos.py   # dashboard
```

Then open `unity/` with Unity 6000.6.11f1 and load the scene `VuelosAR`. Vuforia needs **your own license
key**: set it in Vuforia Configuration (that file is git-ignored and not published).

Tests: `python -m pytest api/tests streamlit/tests -q` (Streamlit tests need the API running on port 8001).

## Data

- `datasets/MAD17.csv` is **not included** (course dataset). Place it in `datasets/` (or set `MAD17_PATH`).
- Destination coordinates come partly from [GeoNames](https://www.geonames.org/) `cities15000`
  (CC BY 4.0). Some approximate ones were proposed by a local LLM (`datasets/destinos_ollama.csv`)
  and are not authoritative.
