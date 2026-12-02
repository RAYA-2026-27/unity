"""
KneeGuard · Servidor FastAPI
============================
Fa servir dues IA:
  - El nostre model de risc de lesió de genoll (modelo_rodilla.joblib, entrenat a Colab).
  - Un model de llenguatge local amb Ollama (llama3.2) per al xat.

Endpoints:
  GET  /stats               → estadístiques del model (estadisticas.json)
  GET  /players             → jugadors amb el seu risc (jugadores.csv)
  GET  /players/{player_id} → un jugador concret
  POST /predict             → calcula el risc d'un jugador descrit per l'usuari
  POST /xat                 → xat amb Ollama (el fa servir el client de Unity)
  POST /chat                → xat amb Ollama amb les dades d'un jugador com a context

Arrencar (a la carpeta xat_ia, amb Ollama obert):
  Només aquest ordinador:          py -m uvicorn api:app --reload
  Per a la demo (Wi-Fi / mòbil):   py -m uvicorn api:app --host 0.0.0.0 --port 8000 --reload

Requisit: scikit-learn 1.6.1 (la mateixa versió que a Colab), si no el model no es carrega:
  py -m pip install scikit-learn==1.6.1
"""

import json
from pathlib import Path
from typing import Literal, Optional

import joblib
import numpy as np
import pandas as pd
from fastapi import FastAPI, HTTPException, Query
from fastapi.responses import JSONResponse, Response
from openai import OpenAI, APIError
from pydantic import BaseModel, ConfigDict, Field, create_model

app = FastAPI(
    title="KneeGuard API",
    description="Risc de lesió de genoll en futbolistes + assistent de prevenció amb Ollama.",
)

CARPETA = Path(__file__).parent

# El nom ha de coincidir amb un model descarregat a Ollama.
MODEL = "llama3.2"

client = OpenAI(
    base_url="http://127.0.0.1:11434/v1/",
    api_key="ollama",
    timeout=120.0,
    max_retries=0
)


# ---------------------------------------------------------------------------
# Càrrega dels fitxers en arrencar el servidor (una sola vegada)
# ---------------------------------------------------------------------------
try:
    artefactes = joblib.load(CARPETA / "modelo_rodilla.joblib")
except AttributeError as error:
    # Passa quan la versió de scikit-learn no és la mateixa que la de Colab
    raise RuntimeError(
        "No s'ha pogut carregar modelo_rodilla.joblib. "
        "Instal·la la mateixa versió de scikit-learn que a Colab: "
        "py -m pip install scikit-learn==1.6.1"
    ) from error

MODELO = artefactes["modelo"]                       # Pipeline: preprocessat + Gradient Boosting
LIMITES = np.asarray(artefactes["LIMITES"])         # 9 talls que separen els 10 decils
TASA_REAL = np.asarray(artefactes["TASA_REAL"])     # taxa real de lesió de genoll de cada decil (test)
NUM = list(artefactes["NUM"])                       # variables numèriques del model
CAT = list(artefactes["CAT"])                       # variables categòriques del model

ESTADISTICAS = json.loads((CARPETA / "estadisticas.json").read_text(encoding="utf-8"))

# Passem el CSV per JSON perquè els NaN es converteixin en null (JSON no accepta NaN)
_jugadores_df = pd.read_csv(CARPETA / "jugadores.csv")
JUGADORES = json.loads(_jugadores_df.to_json(orient="records", force_ascii=False))
JUGADORES_PER_ID = {j["player_id"]: j for j in JUGADORES}
# Resposta de /players ja preparada: així no es torna a convertir a JSON a cada petició
JUGADORES_RESPOSTA = json.dumps(JUGADORES, ensure_ascii=False).encode("utf-8")


# ---------------------------------------------------------------------------
# Funció de risc (la mateixa lògica que riesgo() del quadern de Colab)
# ---------------------------------------------------------------------------
def semaforo_de_decil(decil):
    # Decil 10 = alt, 7-9 = mitjà, 1-6 = baix
    return "ALTO" if decil == 10 else "MEDIO" if decil >= 7 else "BAJO"


def calcular_riesgo(jugador):
    # 1) Fila amb les columnes en el mateix ordre que a l'entrenament
    fila = pd.DataFrame([jugador])[NUM + CAT]
    fila[NUM] = fila[NUM].astype(float)            # None → NaN (el Pipeline l'imputa)
    # 2) Puntuació del model
    score = float(MODELO.predict_proba(fila)[0, 1])
    # 3) Decil (1 = menys risc, 10 = més risc)
    decil = int(np.searchsorted(LIMITES, score, side="right")) + 1
    # 4) Taxa real de lesió dels jugadors d'aquest decil
    tasa = float(TASA_REAL[decil - 1])
    return {
        "score": score,
        "decil": decil,
        "semaforo": semaforo_de_decil(decil),
        "tasa_real": tasa,
        "de_cada_100": round(tasa * 100),
    }


# Model de Pydantic per a /predict, creat a partir de les variables del model.
# Valors per defecte = jugador sense lesions prèvies (igual que riesgo() a Colab).
_per_defecte = {c: 0.0 for c in NUM} | {"seasons_since_knee": 99.0, "height": None}
_camps = {c: (Optional[float], _per_defecte[c]) for c in NUM}
_camps |= {c: (str, "unknown") for c in CAT}
Jugador = create_model(
    "Jugador",
    __config__=ConfigDict(extra="forbid"),   # error 422 si s'envia una variable que no existeix
    **_camps,
)


# ---------------------------------------------------------------------------
# Endpoints del model de risc
# ---------------------------------------------------------------------------
@app.get("/stats")
def estadistiques():
    return ESTADISTICAS


@app.get("/players")
def llista_jugadors(semaforo: Optional[Literal["ALTO", "MEDIO", "BAJO"]] = None,
                    limit: Optional[int] = Query(default=None, ge=1)):
    # Sense paràmetres retorna tots els jugadors (és el que fa servir Streamlit)
    if semaforo is None and limit is None:
        return Response(content=JUGADORES_RESPOSTA, media_type="application/json")
    resultat = JUGADORES
    if semaforo is not None:
        resultat = [j for j in resultat if j["semaforo"] == semaforo]
    if limit is not None:
        resultat = resultat[:limit]                 # el CSV ja està ordenat de més a menys risc
    return JSONResponse(content=resultat)


@app.get("/players/{player_id}")
def un_jugador(player_id: int):
    jugador = JUGADORES_PER_ID.get(player_id)
    if jugador is None:
        raise HTTPException(status_code=404, detail="No existeix cap jugador amb aquest id.")
    return jugador


@app.post("/predict")
def predir(jugador: Jugador):
    return calcular_riesgo(jugador.model_dump())


# ---------------------------------------------------------------------------
# Xat amb Ollama
# ---------------------------------------------------------------------------
class Missatge(BaseModel):
    # Només acceptem missatges de l'usuari o de l'assistent.
    role: Literal["user", "assistant"]

    # El contingut ha de ser text i tenir almenys un caràcter.
    content: str = Field(min_length=1)


class EntradaXat(BaseModel):
    # La petició ha de contenir almenys un missatge.
    missatges: list[Missatge] = Field(min_length=1)


class EntradaXatJugador(EntradaXat):
    # Opcional: id del jugador del qual es parla (de jugadores.csv)
    player_id: Optional[int] = None


# La instrucció inicial la defineix el backend, no la interfície.
INSTRUCCIO_SISTEMA = (
    "Ets un assistent per a preparadors físics de futbol "
    "especialitzat en la prevenció de lesions de genoll "
    "(lligament encreuat anterior, lligament lateral intern, "
    "menisc i tendinopatia rotuliana). "
    "Ajudes a identificar factors de risc (fatiga, càrrega "
    "d'entrenament acumulada, lesions prèvies, desequilibris "
    "musculars, mala tècnica en salts i canvis de direcció) "
    "i a proposar exercicis i programes preventius, "
    "com el FIFA 11+, treball de força excèntrica, "
    "propiocepció i control neuromuscular. "
    "Respon en català, de manera clara i pràctica, "
    "amb exercicis concrets, sèries i repeticions quan sigui útil. "
    "Si l'usuari pregunta per temes que no tenen relació amb "
    "la prevenció de lesions de genoll en el futbol, "
    "explica amablement que només pots ajudar amb aquest tema. "
    "No facis diagnòstics: si et descriuen dolor o una possible "
    "lesió, recomana que el jugador el vegi un metge "
    "o fisioterapeuta."
)

NIVELL_CA = {"ALTO": "alt", "MEDIO": "mitjà", "BAJO": "baix"}


def _valor(x, format_="{}", si_falta="desconegut"):
    return si_falta if x is None else format_.format(x)


def context_jugador(j):
    # Text amb les dades del jugador que s'afegeix a la instrucció del sistema
    nom = str(j.get("nombre") or f"Jugador {j['player_id']}").split(" (")[0]
    valor = None if j.get("valor_mercado") is None else j["valor_mercado"] / 1e6
    return (
        f"[Dades del jugador sobre el qual pregunto, calculades pel nostre "
        f"model de risc entrenat amb dades de Transfermarkt] "
        f"nom {nom}; edat {_valor(j.get('age'), '{:.0f}')} anys; "
        f"posició {_valor(j.get('main_position'))}; peu {_valor(j.get('foot'))}; "
        f"alçada {_valor(j.get('height'), '{:.0f}', 'desconeguda')} cm; "
        f"valor de mercat {_valor(valor, '{:.1f}')} M€. "
        f"Risc de lesió de genoll per a la temporada: nivell {NIVELL_CA[j['semaforo']]} "
        f"(decil {j['decil']} de 10); de cada 100 jugadors amb aquest perfil, "
        f"{j['de_cada_100']} es lesionen el genoll. "
        f"Historial: {_valor(j.get('hist_n_knee'), '{:.0f}')} lesions de genoll prèvies "
        f"({_valor(j.get('hist_n_acl'), '{:.0f}')} de lligament encreuat); "
        f"{_valor(j.get('last2_n_inj'), '{:.0f}')} lesions de qualsevol tipus "
        f"en les dues últimes temporades; "
        f"{_valor(j.get('prev_days'), '{:.0f}')} dies de baixa la temporada anterior. "
        f"Fes servir aquestes dades per respondre de manera personalitzada i no "
        f"t'inventis dades del jugador que no hi siguin."
    )


def preguntar_ollama(missatges, instruccio):
    # Rebutgem continguts formats únicament per espais en blanc.
    for missatge in missatges:
        if not missatge.content.strip():
            raise HTTPException(
                status_code=400,
                detail="Els missatges no poden estar buits."
            )

    # L'últim missatge ha de ser la nova entrada de l'usuari.
    if missatges[-1].role != "user":
        raise HTTPException(
            status_code=400,
            detail="L'últim missatge ha de ser de l'usuari."
        )

    # Convertim els objectes de Pydantic en diccionaris
    # amb l'estructura que espera el client del model.
    missatges_model = [{"role": "system", "content": instruccio}]
    for missatge in missatges:
        missatges_model.append(missatge.model_dump())

    try:
        # Aquesta crida espera la resposta completa del model.
        # Utilitzem def perquè el client emprat és síncron.
        resposta_model = client.chat.completions.create(
            model=MODEL,
            messages=missatges_model,
            stream=False
        )

    except APIError:
        # No exposem els detalls interns de l'error al client.
        raise HTTPException(
            status_code=502,
            detail=(
                "No s'ha pogut obtenir una resposta del model. "
                "Comprova que Ollama estigui actiu "
                "i que el model estigui descarregat."
            )
        )

    # Recuperem el text generat.
    text_resposta = resposta_model.choices[0].message.content

    if not text_resposta or not text_resposta.strip():
        raise HTTPException(
            status_code=502,
            detail="El model no ha retornat una resposta de text."
        )

    return {"resposta": text_resposta}


@app.post("/xat")
def conversar(entrada: EntradaXat):
    # Xat sense context de jugador (el fa servir el client de Unity)
    return preguntar_ollama(entrada.missatges, INSTRUCCIO_SISTEMA)


@app.post("/chat")
def conversar_amb_jugador(entrada: EntradaXatJugador):
    # Igual que /xat, però si s'indica player_id afegim les dades del jugador
    # a l'última pregunta de l'usuari. Les posem a la pregunta (i no a la instrucció
    # del sistema) perquè els models petits com llama3.2 hi fan més cas.
    missatges = list(entrada.missatges)
    if entrada.player_id is not None:
        jugador = JUGADORES_PER_ID.get(entrada.player_id)
        if jugador is None:
            raise HTTPException(status_code=404, detail="No existeix cap jugador amb aquest id.")
        ultima = missatges[-1]
        if ultima.role == "user" and ultima.content.strip():
            missatges[-1] = Missatge(
                role="user",
                content=f"{context_jugador(jugador)}\n\nPregunta: {ultima.content}",
            )
    return preguntar_ollama(missatges, INSTRUCCIO_SISTEMA)
