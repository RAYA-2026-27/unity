from typing import Literal

from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field
from openai import OpenAI, APIError

app = FastAPI()

# El nom ha de coincidir amb un model descarregat a Ollama.
MODEL = "llama3.2"

client = OpenAI(
    base_url="http://127.0.0.1:11434/v1/",
    api_key="ollama",
    timeout=120.0,
    max_retries=0
)


class Missatge(BaseModel):
    # Només acceptem missatges de l'usuari o de l'assistent.
    role: Literal["user", "assistant"]

    # El contingut ha de ser text i tenir almenys un caràcter.
    content: str = Field(min_length=1)


class EntradaXat(BaseModel):
    # La petició ha de contenir almenys un missatge.
    missatges: list[Missatge] = Field(min_length=1)


@app.post("/xat")
def conversar(entrada: EntradaXat):
    # Rebutgem continguts formats únicament per espais en blanc.
    for missatge in entrada.missatges:
        if not missatge.content.strip():
            raise HTTPException(
                status_code=400,
                detail="Els missatges no poden estar buits."
            )

    # L'últim missatge ha de ser la nova entrada de l'usuari.
    if entrada.missatges[-1].role != "user":
        raise HTTPException(
            status_code=400,
            detail="L'últim missatge ha de ser de l'usuari."
        )

    # La instrucció inicial la defineix el backend, no la interfície.
    missatges_model = [
        {
            "role": "system",
            "content": (
                        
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
            
        }
    ]

    # Convertim els objectes de Pydantic en diccionaris
    # amb l'estructura que espera el client del model.
    for missatge in entrada.missatges:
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
