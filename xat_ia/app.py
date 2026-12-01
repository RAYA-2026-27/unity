import time  # NOU: per mesurar el temps de resposta

import streamlit as st
import requests

URL_API = "http://127.0.0.1:8000/xat"

st.title("Xat amb intel·ligència artificial")
st.write("Escriu un missatge per consultar el model local.")

# Inicialitzem l'historial només una vegada per sessió.
if "historial_ia" not in st.session_state:
    st.session_state["historial_ia"] = []

# Aquest botó elimina l'historial de la sessió actual.
if st.button("Nova conversa"):
    st.session_state["historial_ia"] = []

# En cada reexecució tornem a mostrar els missatges guardats.
# Mostrar l'historial no implica tornar a consultar FastAPI.
for missatge in st.session_state["historial_ia"]:
    with st.chat_message(missatge["role"]):
        st.write(missatge["content"])

        # NOU: si el missatge té temps guardat, el tornem a mostrar.
        if "temps" in missatge:
            st.caption(f"⏱️ Temps de resposta: {missatge['temps']:.2f} s")

# Retorna el text quan l'usuari envia un missatge.
text = st.chat_input("Escriu el teu missatge")

if text:
    if not text.strip():
        st.warning("Escriu un missatge amb contingut.")

    else:
        nou_missatge = {
            "role": "user",
            "content": text
        }

        # Preparem una llista nova amb l'historial i la pregunta.
        # Encara no modifiquem l'historial guardat.
        conversa = (
            st.session_state["historial_ia"] + [nou_missatge]
        )

        # NOU: a FastAPI només li enviem "role" i "content",
        # sense el camp "temps" que fem servir només a la interfície.
        conversa_api = [
            {"role": m["role"], "content": m["content"]}
            for m in conversa
        ]

        with st.chat_message("user"):
            st.write(text)

        try:
            # El model pot necessitar temps per generar la resposta.
            with st.spinner("El model està generant la resposta..."):
                t0 = time.time()  # NOU: instant abans d'enviar la petició
                resposta = requests.post(
                    URL_API,
                    json={"missatges": conversa_api},
                    timeout=150
                )
                t1 = time.time()  # NOU: instant en què arriba la resposta

            temps = t1 - t0  # NOU: segons que ha trigat a contestar

            # Aquests errors del backend inclouen un missatge de text.
            if resposta.status_code in (400, 502):
                dades_error = resposta.json()
                st.error(dades_error["detail"])

            elif resposta.status_code == 422:
                st.error(
                    "La conversa enviada no té el format esperat."
                )

            else:
                resposta.raise_for_status()
                dades = resposta.json()

                missatge_assistent = {
                    "role": "assistant",
                    "content": dades["resposta"],
                    "temps": temps  # NOU: guardem el temps amb la resposta
                }

                # Guardem la pregunta i la resposta només
                # quan la consulta ha acabat correctament.
                st.session_state["historial_ia"] = (
                    conversa + [missatge_assistent]
                )

                with st.chat_message("assistant"):
                    st.write(dades["resposta"])
                    # NOU: mostrem el temps sota la resposta
                    st.caption(f"⏱️ Temps de resposta: {temps:.2f} s")

        except requests.exceptions.Timeout:
            st.error("S'ha superat el temps d'espera de la consulta.")

        except requests.exceptions.ConnectionError:
            st.error(
                "No s'ha pogut connectar amb FastAPI. "
                "Comprova que el backend estigui en funcionament."
            )

        except requests.exceptions.RequestException:
            st.error("S'ha produït un error en la consulta.")
