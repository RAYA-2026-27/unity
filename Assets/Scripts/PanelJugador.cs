using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Panel de información y consulta de consejo para el jugador seleccionado.
public class PanelJugador : MonoBehaviour
{
    public ApiKneeGuard api;
    public GameObject panelRaiz;
    public TMP_Text textoJugador;
    public TMP_Text textoConsejo;
    public Button botonConsejo;

    private ApiKneeGuard.Jugador jugadorActual;

    public void Configurar(ApiKneeGuard apiKneeGuard, GameObject raiz, TMP_Text jugador, TMP_Text consejo, Button boton)
    {
        api = apiKneeGuard;
        panelRaiz = raiz;
        textoJugador = jugador;
        textoConsejo = consejo;
        botonConsejo = boton;
        if (botonConsejo != null) botonConsejo.onClick.AddListener(PedirConsejo);
        if (panelRaiz != null) panelRaiz.SetActive(false);
    }

    private void Awake()
    {
        if (botonConsejo != null) botonConsejo.onClick.AddListener(PedirConsejo);
        if (panelRaiz != null) panelRaiz.SetActive(false);
    }

    public void Mostrar(ApiKneeGuard.Jugador jugador)
    {
        jugadorActual = jugador;
        if (panelRaiz != null) panelRaiz.SetActive(true);
        if (textoJugador != null)
        {
            textoJugador.text = jugador.nombre + "\n" + NombrePosicion(jugador.main_position) + " · " +
                jugador.age.ToString("F1") + " años\nRiesgo " + jugador.semaforo + " · " +
                jugador.de_cada_100 + " de cada 100\nLesiones de rodilla previas: " + jugador.hist_n_knee;
        }
        if (textoConsejo != null) textoConsejo.text = "Pulsa «Pedir consejo a la IA».";
    }

    private string NombrePosicion(string posicion)
    {
        if (posicion == "Goalkeeper") return "Portero";
        if (posicion == "Defender") return "Defensa";
        if (posicion == "Midfield") return "Centrocampista";
        if (posicion == "Attack") return "Delantero";
        return "Posición desconocida";
    }

    public void PedirConsejo()
    {
        if (api == null || jugadorActual == null) return;
        if (textoConsejo != null) textoConsejo.text = "La IA está pensando…";
        if (botonConsejo != null) botonConsejo.interactable = false;
        api.PedirConsejo(jugadorActual,
            "¿Qué ejercicios de prevención recomiendas para este jugador?",
            TerminarConsejo);
    }

    private void TerminarConsejo(string respuesta, string error)
    {
        if (textoConsejo != null)
            textoConsejo.text = string.IsNullOrEmpty(error) ? respuesta : "Error: " + error;
        if (botonConsejo != null) botonConsejo.interactable = true;
    }
}
