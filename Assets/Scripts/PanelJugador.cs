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
            string riesgo = jugador.semaforo == "ALTO" ? "<color=#FF6C6C>Riesgo alto</color>" :
                jugador.semaforo == "MEDIO" ? "<color=#D4900F>Riesgo medio</color>" :
                "<color=#2F9E66>Riesgo bajo</color>";
            textoJugador.text = jugador.nombre + " · " + riesgo +
                "\n\n<color=#A3A2A0>Decil de riesgo</color>\n" + jugador.decil + " de 10" +
                "\n\n<color=#A3A2A0>Jugadores como él que se lesionan</color>\n" +
                jugador.de_cada_100 + " de cada 100" +
                "\n\n<color=#A3A2A0>Lesiones de rodilla previas</color>\n" + jugador.hist_n_knee +
                "\n\n<color=#A3A2A0>Lesiones (últimas 2 temp.)</color>\n" + jugador.last2_n_inj;
            textoJugador.textWrappingMode = TextWrappingModes.Normal;
        }
        if (textoConsejo != null) textoConsejo.text =
            "De cada 100 jugadores con un riesgo parecido al suyo, " + jugador.de_cada_100 +
            " se lesionaron la rodilla.";
    }

    public void CerrarFicha()
    {
        if (panelRaiz != null) panelRaiz.SetActive(false);
        jugadorActual = null;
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
