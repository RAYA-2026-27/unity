"""
KneeGuard · Frontend Streamlit
==============================
Muestra las estadísticas de la IA y permite interactuar con ella a través del
servidor FastAPI (api.py). Streamlit NUNCA carga el modelo: todo pasa por la API.

Mientras un endpoint de la API todavía no exista, la app usa los ficheros
locales de esta carpeta ("modo local"):
    estadisticas.json  → pestaña Estadísticas
    jugadores.csv      → pestaña Plantilla

Ejecutar (con api.py y Ollama en marcha):
    py -m streamlit run app.py

Elementos de Streamlit que usa (y para qué), según el enunciado:
    - Visualización de datos: st.metric, st.dataframe, gráficas de Plotly.
    - Widgets: sliders, selectbox, multiselect, toggles, botones.
    - Chat bot: st.chat_input + st.chat_message, conectado a /chat de la API (Ollama).
    - Estado de sesión: jugador elegido, filtros, historial del chat, último cálculo.
    - Caché: st.cache_data para no repetir llamadas a la API ni lecturas de ficheros.
    - Persistencia entre sesiones: base de datos SQLite (kneeguard.db) con los
      planes de prevención de cada jugador; siguen ahí aunque se cierre la app.
    - Campo: seguimiento GPS simulado (animación de Plotly) y mapa de calor por jugador.
"""

import json
import math
import sqlite3
import time
from contextlib import closing
from datetime import datetime
from pathlib import Path

import numpy as np
import pandas as pd
import plotly.express as px
import requests
import streamlit as st

# ---------------------------------------------------------------------------
# Configuración
# ---------------------------------------------------------------------------
URL_API = "http://127.0.0.1:8000"   # cambiar por la IP del portátil para la demo
CARPETA = Path(__file__).parent

# Semáforo: decil 10 = alto, 7-9 = medio, 1-6 = bajo (igual que riesgo() en Colab)
COLOR_SEMAFORO = {"ALTO": "#C8372D", "MEDIO": "#D4900F", "BAJO": "#2F9E66"}
ETIQUETA_SEMAFORO = {"ALTO": "Alto", "MEDIO": "Medio", "BAJO": "Bajo"}
# Texto con color para títulos (sintaxis de Streamlit :color[texto])
TITULO_SEMAFORO = {"ALTO": ":red[Riesgo alto]", "MEDIO": ":orange[Riesgo medio]", "BAJO": ":green[Riesgo bajo]"}

POSICIONES = {"Defensa": "Defender", "Centrocampista": "Midfield",
              "Delantero": "Attack", "Portero": "Goalkeeper"}
PIES = {"Derecho": "right", "Izquierdo": "left", "Ambos": "both"}

st.set_page_config(page_title="KneeGuard", layout="wide")


# ---------------------------------------------------------------------------
# Persistencia entre sesiones: base de datos SQLite con los planes de prevención
# ---------------------------------------------------------------------------
# El fichero kneeguard.db se crea solo la primera vez, en esta misma carpeta.
# A diferencia de st.session_state (que se pierde al cerrar la pestaña),
# lo que se guarda aquí sigue disponible en cualquier sesión futura.
RUTA_DB = CARPETA / "kneeguard.db"

EJERCICIOS = ["FIFA 11+ (calentamiento preventivo)", "Fuerza excéntrica (isquiotibiales y cuádriceps)",
              "Propiocepción y equilibrio", "Técnica de salto y aterrizaje",
              "Control de carga y minutos", "Revisión con fisioterapia"]
RESPONSABLES = ["Preparador físico", "Fisioterapeuta", "Médico", "Readaptador"]
ESTADOS = ["Pendiente", "En curso", "Completado"]


def conectar():
    """Abre la base de datos y crea la tabla si todavía no existe."""
    con = sqlite3.connect(RUTA_DB)
    con.execute("""
        CREATE TABLE IF NOT EXISTS planes (
            player_id   INTEGER PRIMARY KEY,   -- un plan por jugador
            nombre      TEXT NOT NULL,
            semaforo    TEXT,
            ejercicios  TEXT,                  -- lista guardada como JSON
            responsable TEXT,
            estado      TEXT,
            notas       TEXT,
            actualizado TEXT
        )""")
    return con


def leer_plan(player_id):
    with closing(conectar()) as con:
        fila = con.execute("SELECT ejercicios, responsable, estado, notas, actualizado "
                           "FROM planes WHERE player_id = ?", (int(player_id),)).fetchone()
    if fila is None:
        return None
    return {"ejercicios": json.loads(fila[0] or "[]"), "responsable": fila[1],
            "estado": fila[2], "notas": fila[3] or "", "actualizado": fila[4]}


def guardar_plan(player_id, nombre, semaforo, ejercicios, responsable, estado, notas):
    """Crea el plan del jugador o lo actualiza si ya existía."""
    ahora = datetime.now().strftime("%d/%m/%Y %H:%M")
    with closing(conectar()) as con, con:   # el segundo "con" confirma (commit) los cambios
        con.execute("""
            INSERT INTO planes (player_id, nombre, semaforo, ejercicios, responsable, estado, notas, actualizado)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(player_id) DO UPDATE SET
                nombre = excluded.nombre, semaforo = excluded.semaforo,
                ejercicios = excluded.ejercicios, responsable = excluded.responsable,
                estado = excluded.estado, notas = excluded.notas, actualizado = excluded.actualizado
        """, (int(player_id), nombre, semaforo, json.dumps(ejercicios, ensure_ascii=False),
              responsable, estado, notas, ahora))


def borrar_plan(player_id):
    with closing(conectar()) as con, con:
        con.execute("DELETE FROM planes WHERE player_id = ?", (int(player_id),))


def leer_todos_los_planes():
    with closing(conectar()) as con:
        return pd.read_sql_query("SELECT * FROM planes ORDER BY actualizado DESC", con)



def semaforo_de_decil(decil):
    return "ALTO" if decil == 10 else "MEDIO" if decil >= 7 else "BAJO"


# ---------------------------------------------------------------------------
# Estado de la sesión: se inicializa una sola vez por pestaña del navegador
# ---------------------------------------------------------------------------
VALORES_INICIALES = {
    "historial_ia": [],                         # conversación con el asistente
    "jugador_id": None,                         # jugador elegido en la Plantilla
    "filtro_semaforo": ["ALTO", "MEDIO", "BAJO"],
    "ultimo_calculo": None,                     # último resultado del simulador
    "semilla_equipo": 7,                        # equipo de ejemplo de la pestaña Campo
}
for clave, valor in VALORES_INICIALES.items():
    st.session_state.setdefault(clave, valor)


# ---------------------------------------------------------------------------
# Acceso a datos (con caché). Primero la API; si no responde, ficheros locales.
# ---------------------------------------------------------------------------
@st.cache_data(ttl=60, show_spinner=False)
def api_get(ruta):
    """GET a la API. Devuelve el JSON, o None si la API o el endpoint no existen."""
    try:
        r = requests.get(f"{URL_API}{ruta}", timeout=5)
        if r.status_code == 200:
            return r.json()
    except requests.exceptions.RequestException:
        pass
    return None


@st.cache_data(show_spinner=False)
def leer_json_local(nombre):
    ruta = CARPETA / nombre
    if ruta.exists():
        return json.loads(ruta.read_text(encoding="utf-8"))
    return None


@st.cache_data(show_spinner=False)
def leer_csv_local(nombre):
    ruta = CARPETA / nombre
    return pd.read_csv(ruta) if ruta.exists() else None


def cargar_estadisticas():
    datos = api_get("/stats")
    if datos is not None:
        return datos, "API"
    datos = leer_json_local("estadisticas.json")
    return datos, ("local" if datos is not None else None)


def limpiar_nombres(df):
    """Quita el número entre paréntesis del nombre ("Evan Ferguson (648046)" → "Evan Ferguson").
    Si un jugador no tiene nombre, se muestra "Jugador <id>"."""
    df = df.copy()
    nombre = (df["nombre"].fillna("").astype(str)
              .str.replace(r"\s*\(\d+\)\s*$", "", regex=True).str.strip())
    df["nombre"] = nombre.where(nombre != "", "Jugador " + df["player_id"].astype(str))
    return df


def cargar_jugadores():
    datos = api_get("/players")
    if datos is not None:
        return limpiar_nombres(pd.DataFrame(datos)), "API"
    datos = leer_csv_local("jugadores.csv")
    if datos is None:
        return None, None
    return limpiar_nombres(datos), "local"


@st.cache_data(ttl=30, show_spinner=False)
def api_activa():
    """Comprueba si FastAPI responde (todas las apps FastAPI tienen /openapi.json)."""
    try:
        return requests.get(f"{URL_API}/openapi.json", timeout=3).status_code == 200
    except requests.exceptions.RequestException:
        return False


def aviso_origen(origen, fichero, endpoint):
    if origen == "local":
        st.caption(f"Modo local: datos de `{fichero}`. Cuando exista `{endpoint}` en la API, se usará la API.")


# ---------------------------------------------------------------------------
# Barra lateral: estado de la conexión
# ---------------------------------------------------------------------------
with st.sidebar:
    st.title("KneeGuard")
    st.caption("Riesgo de lesión de rodilla por jugador y temporada.")
    if api_activa():
        st.success("Servidor FastAPI conectado")
    else:
        st.error("No se puede conectar con FastAPI")
        st.caption(f"Arrancadlo en la carpeta xat_ia: `py -m uvicorn api:app --reload` (URL: {URL_API})")
    if st.button("Recargar datos"):
        st.cache_data.clear()      # vacía la caché para volver a pedir los datos
        st.rerun()
    st.divider()
    st.caption("Herramienta de apoyo a la decisión, no un diagnóstico médico.")

estadisticas, origen_est = cargar_estadisticas()
jugadores, origen_jug = cargar_jugadores()

tab_est, tab_plantilla, tab_planes, tab_campo, tab_sim, tab_chat = st.tabs(
    ["Estadísticas de la IA", "Plantilla", "Planes de prevención", "Campo", "Simulador", "Asistente"])


# ---------------------------------------------------------------------------
# Pestaña 1 · Estadísticas de la IA
# ---------------------------------------------------------------------------
with tab_est:
    st.header("Fiabilidad del modelo")
    if estadisticas is None:
        st.warning("No hay estadísticas: falta `/stats` en la API y el fichero `estadisticas.json`.")
    else:
        aviso_origen(origen_est, "estadisticas.json", "/stats")
        t = estadisticas["test"]
        st.write(f"Modelo elegido: **{estadisticas['modelo_elegido']}**. "
                 "Resultados en las temporadas de test (2023/24 y 2024/25), que el modelo no vio al entrenar.")

        c1, c2, c3, c4 = st.columns(4)
        c1.metric("Lesiones cubiertas vigilando al 10 %", f"{t['recall_top10']:.0%}",
                  help="De todas las lesiones de rodilla reales, qué parte está en el 10 % de jugadores con más riesgo.")
        c2.metric("Veces mejor que al azar", f"×{t['lift_top10']:.1f}",
                  help="Lift en el top 10 %: cuántas veces más lesiones hay en ese grupo que eligiendo al azar.")
        c3.metric("ROC-AUC", f"{t['roc_auc']:.2f}", help="0,5 = azar · 1 = perfecto. Mide si el modelo sabe ordenar.")
        c4.metric("PR-AUC", f"{t['pr_auc']:.3f}", delta=f"azar: {t['tasa_media']:.3f}", delta_color="off",
                  help="La métrica adecuada cuando la lesión es rara. El azar vale la tasa media de lesión.")

        # Tasa real de lesión por decil, coloreada con el semáforo
        tasas = estadisticas["tasa_por_decil"]
        df_dec = pd.DataFrame({"Decil": range(1, len(tasas) + 1), "Se lesionan (de cada 100)": tasas})
        df_dec["Nivel"] = df_dec["Decil"].map(lambda d: ETIQUETA_SEMAFORO[semaforo_de_decil(d)])
        fig = px.bar(df_dec, x="Decil", y="Se lesionan (de cada 100)", color="Nivel",
                     color_discrete_map={ETIQUETA_SEMAFORO[k]: v for k, v in COLOR_SEMAFORO.items()},
                     text=df_dec["Se lesionan (de cada 100)"].round(1),
                     title="Cuanto más alto el decil de riesgo, más lesiones reales")
        fig.update_layout(xaxis=dict(dtick=1), legend_title_text="")
        st.plotly_chart(fig, width="stretch")

        col_a, col_b = st.columns(2)
        with col_a:
            st.subheader("Comparativa de modelos (validación)")
            comp = pd.DataFrame(estadisticas["comparativa_validacion"])
            st.dataframe(comp.style.format({"ROC-AUC": "{:.3f}", "PR-AUC": "{:.3f}",
                                            "Recall top 10%": "{:.1%}", "Lift top 10%": "×{:.2f}"}),
                         hide_index=True, width="stretch")
            st.caption("Se eligió el modelo con mayor PR-AUC en validación, criterio fijado de antemano.")
        with col_b:
            st.subheader("Qué variables pesan más")
            imp = (pd.Series(estadisticas["importancia_variables"]).sort_values()
                   .rename_axis("Variable").reset_index(name="Importancia"))
            fig_imp = px.bar(imp, x="Importancia", y="Variable", orientation="h")
            fig_imp.update_traces(marker_color="#0E5A8A")
            st.plotly_chart(fig_imp, width="stretch")
            st.caption("Importancia por permutación: cuánto empeora el modelo al desordenar cada variable.")


# ---------------------------------------------------------------------------
# Pestaña 2 · Plantilla
# ---------------------------------------------------------------------------
with tab_plantilla:
    st.header("Jugadores ordenados por riesgo")
    if jugadores is None:
        st.info("Todavía no hay jugadores: falta `/players` en la API y el fichero `jugadores.csv`. "
                "Ejecutad la celda de exportación en Colab y copiad `jugadores.csv` a la carpeta `xat_ia`.")
    else:
        aviso_origen(origen_jug, "jugadores.csv", "/players")
        f1, f2 = st.columns([2, 1])
        buscar = f1.text_input("Buscar por nombre", placeholder="Escribe parte del nombre…")
        st.multiselect("Nivel de riesgo", ["ALTO", "MEDIO", "BAJO"], key="filtro_semaforo",
                       format_func=lambda s: ETIQUETA_SEMAFORO[s])
        n_max = f2.slider("Mostrar como máximo", 10, 500, 50, step=10)

        vista = jugadores[jugadores["semaforo"].isin(st.session_state["filtro_semaforo"])]
        if buscar:
            vista = vista[vista["nombre"].fillna("").str.contains(buscar, case=False)]
        vista = vista.sort_values("score", ascending=False).head(n_max)

        tabla = vista.assign(
            Nivel=vista["semaforo"].map(ETIQUETA_SEMAFORO),
            Edad=vista["age"].round().astype("Int64"),
            Valor=(vista["valor_mercado"] / 1e6).round(1),
        )[["nombre", "main_position", "Edad", "Valor", "Nivel", "de_cada_100"]]
        st.dataframe(tabla.rename(columns={"nombre": "Jugador", "main_position": "Posición",
                                           "Valor": "Valor (M€)", "de_cada_100": "Se lesionan (de cada 100)"}),
                     hide_index=True, width="stretch")

        k1, k2, k3 = st.columns(3)
        k1.metric("Jugadores en la lista", f"{len(jugadores):,}".replace(",", "."))
        k2.metric("Riesgo alto", int((jugadores["semaforo"] == "ALTO").sum()))
        k3.metric("Riesgo medio", int((jugadores["semaforo"] == "MEDIO").sum()))

        # Selección de jugador: se guarda en session_state para usarla en el Asistente
        if not vista.empty:
            opciones = vista["player_id"].tolist()
            nombres = dict(zip(vista["player_id"], vista["nombre"].fillna("Sin nombre")))
            indice = opciones.index(st.session_state["jugador_id"]) if st.session_state["jugador_id"] in opciones else 0
            elegido = st.selectbox("Ver ficha de", opciones, index=indice, format_func=lambda i: nombres[i])
            st.session_state["jugador_id"] = elegido
            j = vista[vista["player_id"] == elegido].iloc[0]
            with st.container(border=True):
                st.subheader(f"{j['nombre']} · {TITULO_SEMAFORO[j['semaforo']]}")
                a, b, c, d = st.columns(4)
                a.metric("Decil de riesgo", f"{int(j['decil'])} de 10")
                b.metric("Jugadores como él que se lesionan", f"{int(j['de_cada_100'])} de cada 100",
                         help="Tasa real de lesión de rodilla de los jugadores de su mismo decil en las temporadas de test.")
                c.metric("Lesiones de rodilla previas", int(j["hist_n_knee"]))
                d.metric("Lesiones (últimas 2 temp.)", int(j["last2_n_inj"]))
                st.caption("De cada 100 jugadores con un riesgo parecido al suyo, tantos se lesionaron la rodilla. "
                           "Pregunta por este jugador en la pestaña Asistente.")

            # Plan de prevención del jugador (se guarda en SQLite)
            plan = leer_plan(elegido)
            with st.container(border=True):
                st.subheader("Plan de prevención")
                if plan:
                    st.caption(f"Guardado por última vez el {plan['actualizado']}.")
                else:
                    st.caption("Este jugador todavía no tiene plan.")
                with st.form(f"plan_{elegido}"):
                    ejercicios = st.multiselect(
                        "Ejercicios", EJERCICIOS,
                        default=[e for e in (plan["ejercicios"] if plan else []) if e in EJERCICIOS])
                    c1, c2 = st.columns(2)
                    responsable = c1.selectbox(
                        "Responsable", RESPONSABLES,
                        index=RESPONSABLES.index(plan["responsable"]) if plan and plan["responsable"] in RESPONSABLES else 0)
                    estado = c2.selectbox(
                        "Estado", ESTADOS,
                        index=ESTADOS.index(plan["estado"]) if plan and plan["estado"] in ESTADOS else 0)
                    notas = st.text_area("Notas", value=plan["notas"] if plan else "",
                                         placeholder="Ej.: molestias leves tras el partido, revisar el jueves")
                    if st.form_submit_button("Guardar plan", type="primary"):
                        guardar_plan(elegido, j["nombre"], j["semaforo"], ejercicios, responsable, estado, notas)
                        st.success("Plan guardado. Seguirá aquí aunque cierres la app.")


# ---------------------------------------------------------------------------
# Pestaña 3 · Planes de prevención (lee la base de datos SQLite)
# ---------------------------------------------------------------------------
with tab_planes:
    st.header("Planes de prevención guardados")
    st.write("Se guardan en una base de datos (SQLite, fichero `kneeguard.db`): siguen aquí "
             "aunque cierres la app o reinicies el ordenador.")
    planes = leer_todos_los_planes()
    if planes.empty:
        st.info("Todavía no hay planes. Crea uno desde la ficha de un jugador en la pestaña Plantilla.")
    else:
        k1, k2, k3 = st.columns(3)
        k1.metric("Planes", len(planes))
        k2.metric("En curso", int((planes["estado"] == "En curso").sum()))
        k3.metric("Completados", int((planes["estado"] == "Completado").sum()))

        tabla_planes = pd.DataFrame({
            "Jugador": planes["nombre"],
            "Riesgo": planes["semaforo"].map(ETIQUETA_SEMAFORO),
            "Ejercicios": planes["ejercicios"].map(lambda t: ", ".join(json.loads(t or "[]"))),
            "Responsable": planes["responsable"],
            "Estado": planes["estado"],
            "Notas": planes["notas"],
            "Última modificación": planes["actualizado"],
        })
        st.dataframe(tabla_planes, hide_index=True, width="stretch")

        with st.expander("Borrar un plan"):
            nombres_planes = dict(zip(planes["player_id"], planes["nombre"]))
            a_borrar = st.selectbox("Plan", list(nombres_planes), format_func=lambda i: nombres_planes[i])
            if st.button("Borrar plan"):
                borrar_plan(a_borrar)
                st.rerun()


# ---------------------------------------------------------------------------
# Pestaña 4 · Campo: seguimiento GPS SIMULADO y mapa de calor
# ---------------------------------------------------------------------------
# No tenemos GPS real de los jugadores: generamos posiciones de ejemplo alrededor
# de la zona de cada posición. Con chalecos GPS del club se vería igual.
LARGO, ANCHO = 105, 68          # medidas del campo en metros
POSICION_ES = {"Goalkeeper": "Portero", "Defender": "Defensa",
               "Midfield": "Centrocampista", "Attack": "Delantero"}
# Formación 4-3-3: zona base (x, y) de cada puesto y cuánto se mueve (radio x, radio y)
FORMACION = {
    "Goalkeeper": [(6, 34)],
    "Defender": [(26, 10), (22, 26), (22, 42), (26, 58)],
    "Midfield": [(48, 17), (44, 34), (48, 51)],
    "Attack": [(74, 12), (80, 34), (74, 56)],
}
MOVILIDAD = {"Goalkeeper": (4, 7), "Defender": (12, 8), "Midfield": (16, 11), "Attack": (14, 11)}


def elegir_equipo(jug, semilla):
    """11 jugadores de ejemplo en 4-3-3. Se eligen más a menudo jugadores en rojo y
    amarillo para que la demo muestre los tres niveles del semáforo."""
    peso = jug["semaforo"].map({"ALTO": 6.0, "MEDIO": 2.0, "BAJO": 1.0})
    filas = []
    for i, (pos, puestos) in enumerate(FORMACION.items()):
        cand = jug[jug["main_position"] == pos]
        elegidos = cand.sample(len(puestos), weights=peso[cand.index], random_state=semilla + i)
        for (bx, by), (_, fila) in zip(puestos, elegidos.iterrows()):
            filas.append({**fila.to_dict(), "base_x": bx, "base_y": by})
    equipo = pd.DataFrame(filas)
    equipo["dorsal"] = range(1, len(equipo) + 1)
    return equipo


@st.cache_data(show_spinner=False)
def simular_gps(ids, posiciones, bases, semilla, minutos=90, puntos_por_minuto=25):
    """Trayectoria simulada de cada jugador: un paseo aleatorio que siempre vuelve
    hacia su zona (proceso de Ornstein-Uhlenbeck). Devuelve una fila por punto GPS."""
    rng = np.random.default_rng(semilla)
    n = minutos * puntos_por_minuto
    filas = []
    for pid, pos, (bx, by) in zip(ids, posiciones, bases):
        rx, ry = MOVILIDAD[pos]
        x, y = float(bx), float(by)
        for t in range(n):
            x += 0.15 * (bx - x) + rng.normal(0, rx * 0.25)
            y += 0.15 * (by - y) + rng.normal(0, ry * 0.25)
            x, y = min(max(x, 1), LARGO - 1), min(max(y, 1), ANCHO - 1)
            filas.append((pid, t // puntos_por_minuto + 1, x, y))
    return pd.DataFrame(filas, columns=["player_id", "minuto", "x", "y"])


def dibujar_campo(fig):
    """Líneas del campo de fútbol sobre una figura de Plotly."""
    linea = dict(color="rgba(255,255,255,0.75)", width=2)
    formas = [
        dict(type="rect", x0=0, y0=0, x1=LARGO, y1=ANCHO),
        dict(type="line", x0=LARGO / 2, y0=0, x1=LARGO / 2, y1=ANCHO),
        dict(type="circle", x0=LARGO / 2 - 9.15, y0=ANCHO / 2 - 9.15, x1=LARGO / 2 + 9.15, y1=ANCHO / 2 + 9.15),
        dict(type="rect", x0=0, y0=13.85, x1=16.5, y1=54.15),
        dict(type="rect", x0=LARGO - 16.5, y0=13.85, x1=LARGO, y1=54.15),
        dict(type="rect", x0=0, y0=24.85, x1=5.5, y1=43.15),
        dict(type="rect", x0=LARGO - 5.5, y0=24.85, x1=LARGO, y1=43.15),
    ]
    for f in formas:
        fig.add_shape(**f, line=linea, layer="below" if f["type"] != "line" else "above")
    fig.update_xaxes(range=[-2, LARGO + 2], visible=False)
    fig.update_yaxes(range=[-2, ANCHO + 2], visible=False, scaleanchor="x", scaleratio=1)
    fig.update_layout(plot_bgcolor="#2E7D4F", paper_bgcolor="rgba(0,0,0,0)",
                      margin=dict(l=10, r=10, t=40, b=10))
    return fig


with tab_campo:
    st.header("Campo: seguimiento y zonas de carga")
    st.warning("Datos GPS simulados para la demo. Con los chalecos GPS de un club, esta vista mostraría "
               "las posiciones reales. El mapa de calor indica dónde acumula carga el jugador: "
               "el modelo predice el riesgo de la temporada, no dónde ocurrirá una lesión.")
    if jugadores is None:
        st.info("Hace falta la lista de jugadores (`/players` o `jugadores.csv`).")
    else:
        if st.button("Otro equipo de ejemplo"):
            st.session_state["semilla_equipo"] += 1
        semilla = st.session_state["semilla_equipo"]
        equipo = elegir_equipo(jugadores, semilla)
        gps = simular_gps(tuple(equipo["player_id"]), tuple(equipo["main_position"]),
                          tuple(zip(equipo["base_x"], equipo["base_y"])), semilla)
        gps = gps.merge(equipo[["player_id", "nombre", "dorsal", "semaforo", "main_position"]], on="player_id")
        gps["Nivel"] = gps["semaforo"].map(ETIQUETA_SEMAFORO)
        gps["Posición"] = gps["main_position"].map(POSICION_ES)

        # 1) Partido en movimiento: una posición por minuto, con botón de Play
        por_minuto = gps.groupby(["minuto", "player_id"], as_index=False).last()
        fig_mov = px.scatter(
            por_minuto, x="x", y="y", animation_frame="minuto", animation_group="player_id",
            color="Nivel", text="dorsal", hover_name="nombre",
            hover_data={"Posición": True, "x": False, "y": False, "dorsal": False, "minuto": False, "Nivel": True},
            color_discrete_map={ETIQUETA_SEMAFORO[k]: v for k, v in COLOR_SEMAFORO.items()},
            category_orders={"Nivel": ["Alto", "Medio", "Bajo"]},
            title="Partido simulado: pulsa Play para ver a los jugadores moverse")
        fig_mov.update_traces(marker=dict(size=22, line=dict(color="white", width=2)),
                              textfont=dict(color="white", size=11))
        fig_mov.layout.updatemenus[0].buttons[0].args[1]["frame"]["duration"] = 150
        st.plotly_chart(dibujar_campo(fig_mov), width="stretch", theme=None)

        # 2) Mapa de calor del jugador elegido
        st.subheader("Mapa de calor de un jugador")
        nombres_eq = dict(zip(equipo["player_id"], equipo["dorsal"].astype(str) + " · " + equipo["nombre"]))
        pid = st.selectbox("Jugador", list(nombres_eq), format_func=lambda i: nombres_eq[i])
        jug_eq = equipo[equipo["player_id"] == pid].iloc[0]
        pts = gps[gps["player_id"] == pid]

        pasos = np.hypot(pts["x"].diff(), pts["y"].diff()).fillna(0)
        c1, c2, c3 = st.columns(3)
        c1.metric("Riesgo de rodilla", f"{ETIQUETA_SEMAFORO[jug_eq['semaforo']]} · {int(jug_eq['de_cada_100'])} de cada 100")
        c2.metric("Distancia recorrida (simulada)", f"{pasos.sum() / 1000:.1f} km")
        c3.metric("Posición", POSICION_ES[jug_eq["main_position"]])

        color = COLOR_SEMAFORO[jug_eq["semaforo"]]
        fig_calor = px.density_contour(pts, x="x", y="y", nbinsx=30, nbinsy=20,
                                       title=f"Dónde acumula carga {jug_eq['nombre']}")
        fig_calor.update_traces(
            contours_coloring="fill", line_width=0, ncontours=12, showscale=False, hoverinfo="skip",
            colorscale=[[0, "rgba(46,125,79,0)"], [0.2, "rgba(255,255,255,0.18)"], [1, color]])
        st.plotly_chart(dibujar_campo(fig_calor), width="stretch", theme=None)
        st.caption("Cuanto más intenso el color, más tiempo pasa el jugador en esa zona. El color es el de su "
                   "nivel de riesgo: así el preparador ve de un vistazo quién está en rojo y dónde trabaja más.")


# ---------------------------------------------------------------------------
# Pestaña 5 · Simulador «¿y si…?» (llama a POST /predict)
# ---------------------------------------------------------------------------
with tab_sim:
    st.header("Simulador: ¿y si…?")
    st.write("Describe un jugador y la IA calcula su nivel de riesgo para la próxima temporada.")

    with st.form("simulador"):
        c1, c2, c3 = st.columns(3)
        edad = c1.slider("Edad", 16, 40, 25)
        posicion = c2.selectbox("Posición", list(POSICIONES))
        pie = c3.selectbox("Pie", list(PIES))
        valor = c1.number_input("Valor de mercado (M€)", 0.01, 200.0, 5.0, step=0.5)
        altura = c2.slider("Altura (cm)", 160, 205, 182)
        lesiones_previas = c3.slider("Lesiones de cualquier tipo en su carrera", 0, 30, 2)

        st.markdown("**Rodilla**")
        r1, r2, r3 = st.columns(3)
        tuvo_rodilla = r1.toggle("Se ha lesionado la rodilla alguna vez")
        hace = r2.slider("¿Hace cuántas temporadas fue la última?", 1, 10, 1)
        cruzado = r3.toggle("Fue de ligamento cruzado")
        st.caption("Las dos últimas opciones solo cuentan si marcas que se ha lesionado la rodilla.")

        st.markdown("**Temporada pasada**")
        p1, p2 = st.columns(2)
        lesiones_pasada = p1.slider("Lesiones la temporada pasada", 0, 10, 0)
        dias_pasada = p2.slider("Días de baja la temporada pasada", 0, 365, 0)

        calcular = st.form_submit_button("Calcular riesgo", type="primary")

    if calcular:
        # Mismos nombres de variables que el modelo; lo que no se indica vale 0 (sin lesiones)
        jugador = {
            "age": edad, "height": altura, "main_position": POSICIONES[posicion], "foot": PIES[pie],
            "log_mv": math.log10(valor * 1_000_000),
            "hist_n_inj": max(lesiones_previas, lesiones_pasada), "prev_n_inj": lesiones_pasada,
            "prev_days": dias_pasada, "last2_n_inj": lesiones_pasada, "last2_days": dias_pasada,
        }
        if tuvo_rodilla:
            jugador.update({"knee_history": 1, "seasons_since_knee": hace, "hist_n_knee": 1,
                            "hist_n_acl": int(cruzado)})
            if hace == 1:
                jugador.update({"prev_n_knee": 1, "prev_n_acl": int(cruzado), "last2_n_knee": 1,
                                "last2_n_acl": int(cruzado)})
            elif hace == 2:
                jugador.update({"last2_n_knee": 1, "last2_n_acl": int(cruzado)})
        try:
            r = requests.post(f"{URL_API}/predict", json=jugador, timeout=10)
            if r.status_code == 404:
                st.warning("El endpoint `/predict` todavía no existe en la API.")
            else:
                r.raise_for_status()
                st.session_state["ultimo_calculo"] = r.json()
        except requests.exceptions.ConnectionError:
            st.error("No se puede conectar con FastAPI.")
        except requests.exceptions.RequestException:
            st.error("La API ha devuelto un error al calcular el riesgo.")

    resultado = st.session_state["ultimo_calculo"]
    if resultado:
        nivel = resultado.get("semaforo") or semaforo_de_decil(resultado["decil"])
        with st.container(border=True):
            st.subheader(TITULO_SEMAFORO[nivel])
            a, b = st.columns(2)
            a.metric("Decil de riesgo", f"{resultado['decil']} de 10")
            b.metric("Jugadores así que se lesionan", f"{resultado['de_cada_100']} de cada 100")
            st.caption("Es la tasa real de lesión de los jugadores de ese decil en las temporadas de test.")


# ---------------------------------------------------------------------------
# Pestaña 6 · Asistente (chat con Ollama a través de la API)
# ---------------------------------------------------------------------------
with tab_chat:
    st.header("Asistente de prevención")
    st.write("Pregunta sobre prevención de lesiones de rodilla o sobre el jugador elegido en la Plantilla.")

    jugador_ctx = None
    if jugadores is not None and st.session_state["jugador_id"] is not None:
        fila = jugadores[jugadores["player_id"] == st.session_state["jugador_id"]]
        if not fila.empty:
            jugador_ctx = fila.iloc[0]
    usar_ctx = st.toggle(f"Incluir los datos de {jugador_ctx['nombre']}" if jugador_ctx is not None
                         else "Incluir los datos del jugador elegido", value=jugador_ctx is not None,
                         disabled=jugador_ctx is None)

    if st.button("Nueva conversación"):
        st.session_state["historial_ia"] = []

    for m in st.session_state["historial_ia"]:
        with st.chat_message(m["role"]):
            st.write(m["content"])
            if "temps" in m:
                st.caption(f"Tiempo de respuesta: {m['temps']:.2f} s")

    texto = st.chat_input("Escribe tu pregunta")
    if texto and texto.strip():
        nuevo = {"role": "user", "content": texto}
        conversa = st.session_state["historial_ia"] + [nuevo]
        conversa_api = [{"role": m["role"], "content": m["content"]} for m in conversa]

        # La API (/chat) añade ella misma los datos del jugador si le pasamos su player_id
        peticion = {"missatges": conversa_api}
        if usar_ctx and jugador_ctx is not None:
            peticion["player_id"] = int(jugador_ctx["player_id"])

        with st.chat_message("user"):
            st.write(texto)
        try:
            with st.spinner("El modelo está generando la respuesta…"):
                t0 = time.time()
                r = requests.post(f"{URL_API}/chat", json=peticion, timeout=150)
                temps = time.time() - t0
            if r.status_code in (400, 404, 502):
                st.error(r.json()["detail"])
            elif r.status_code == 422:
                st.error("La conversación enviada no tiene el formato esperado.")
            else:
                r.raise_for_status()
                respuesta = {"role": "assistant", "content": r.json()["resposta"], "temps": temps}
                st.session_state["historial_ia"] = conversa + [respuesta]
                with st.chat_message("assistant"):
                    st.write(respuesta["content"])
                    st.caption(f"Tiempo de respuesta: {temps:.2f} s")
        except requests.exceptions.Timeout:
            st.error("Se ha superado el tiempo de espera.")
        except requests.exceptions.ConnectionError:
            st.error("No se puede conectar con FastAPI. Comprueba que el backend esté en marcha.")
        except requests.exceptions.RequestException:
            st.error("Se ha producido un error en la consulta.")
