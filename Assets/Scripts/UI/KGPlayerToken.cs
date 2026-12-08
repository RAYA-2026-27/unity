using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Jugador sobre el campo: botón circular del color de su riesgo, con sus iniciales y su nombre debajo.
// Es un botón de UI real (Button + EventSystem), así que funciona con el dedo en Android.
public class KGPlayerToken : MonoBehaviour
{
    public ApiKneeGuard.Jugador Jugador { get; private set; }
    public Button Boton { get; private set; }

    private Image anilloSeleccion;

    public static KGPlayerToken Crear(Transform padre, ApiKneeGuard.Jugador jugador, Vector2 posicionNormalizada,
        Action<KGPlayerToken> alPulsar)
    {
        float diametro = KGTheme.DiametroJugador;
        RectTransform raiz = KGUi.Nodo("Jugador_" + jugador.player_id, padre);
        raiz.anchorMin = raiz.anchorMax = posicionNormalizada;
        raiz.pivot = new Vector2(0.5f, 0.5f);
        raiz.sizeDelta = new Vector2(diametro + 24f, diametro + 24f);
        KGPlayerToken token = raiz.gameObject.AddComponent<KGPlayerToken>();
        token.Jugador = jugador;

        Color colorRiesgo = KGTheme.ColorRiesgo(jugador.semaforo);

        // Anillo de selección (visible cuando su ficha está abierta)
        token.anilloSeleccion = KGUi.Imagen(raiz, "Seleccion", KGTheme.TextoPrincipal, KGSprites.Circulo);
        KGUi.Estirar(token.anilloSeleccion.rectTransform);
        token.anilloSeleccion.enabled = false;

        // Borde claro para separar el círculo del césped
        Image borde = KGUi.Imagen(raiz, "Borde", new Color(0.09f, 0.09f, 0.08f, 0.9f), KGSprites.Circulo);
        borde.rectTransform.anchorMin = borde.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        borde.rectTransform.sizeDelta = new Vector2(diametro + 10f, diametro + 10f);

        // Círculo con el color del riesgo: es el botón
        Image circulo = KGUi.Imagen(raiz, "Circulo", colorRiesgo, KGSprites.Circulo);
        circulo.rectTransform.anchorMin = circulo.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        circulo.rectTransform.sizeDelta = new Vector2(diametro, diametro);
        circulo.raycastTarget = true;

        token.Boton = circulo.gameObject.AddComponent<Button>();
        token.Boton.targetGraphic = circulo;
        KGUi.AplicarEstados(token.Boton);
        token.Boton.onClick.AddListener(() => alPulsar?.Invoke(token));
        circulo.gameObject.AddComponent<KGPressFeedback>().escalaPulsado = 0.92f;

        TextMeshProUGUI iniciales = KGUi.Texto(circulo.transform, "Iniciales", KGTheme.Iniciales(jugador.nombre), 46f,
            KGTheme.TextoPrincipal, FontStyles.Bold, TextAlignmentOptions.Center, false);
        KGUi.Estirar(iniciales.rectTransform);

        // Nombre en una pastilla oscura debajo del círculo, para que se lea sobre el césped
        Image pastilla = KGUi.Imagen(raiz, "Nombre", new Color(0.09f, 0.09f, 0.08f, 0.88f), KGSprites.Redondeado, 24f);
        RectTransform rectPastilla = pastilla.rectTransform;
        rectPastilla.anchorMin = rectPastilla.anchorMax = new Vector2(0.5f, 0f);
        rectPastilla.pivot = new Vector2(0.5f, 1f);
        rectPastilla.anchoredPosition = new Vector2(0f, 6f);
        rectPastilla.sizeDelta = new Vector2(190f, 54f);
        TextMeshProUGUI nombre = KGUi.Texto(pastilla.transform, "Texto", KGTheme.NombreCorto(jugador.nombre), 30f,
            KGTheme.TextoPrincipal, FontStyles.Bold, TextAlignmentOptions.Center, false);
        KGUi.Estirar(nombre.rectTransform, 14, 14, 0, 0);

        return token;
    }

    public void MarcarSeleccionado(bool seleccionado)
    {
        if (anilloSeleccion != null) anilloSeleccion.enabled = seleccionado;
    }
}
