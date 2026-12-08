using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Indicador de conexión con el servidor (punto de color + texto). Al tocarlo se abren los ajustes del servidor.
public class KGConnectionPill : MonoBehaviour
{
    public enum Estado { Conectando, Conectado, Demo }

    private Image punto;
    private TextMeshProUGUI texto;
    private float fase;
    private Estado estado;

    public static KGConnectionPill Crear(Transform padre, UnityAction alPulsar)
    {
        Image fondo = KGUi.Tarjeta(padre, "Conexion", KGTheme.Tarjeta, KGTheme.Borde, 46f, 2f);
        fondo.raycastTarget = true;
        KGUi.Horizontal(fondo, 16f, KGUi.Relleno(28, 32, 0, 0), TextAnchor.MiddleCenter);
        // El ancho lo pone la fila de la cabecera a partir del tamaño preferido del contenido
        KGUi.Tamano(fondo, alto: 92, flexibleAncho: 0);

        Button boton = fondo.gameObject.AddComponent<Button>();
        boton.targetGraphic = fondo.transform.GetChild(0).GetComponent<Image>();
        KGUi.AplicarEstados(boton);
        boton.onClick.AddListener(alPulsar);
        fondo.gameObject.AddComponent<KGPressFeedback>();

        KGConnectionPill pastilla = fondo.gameObject.AddComponent<KGConnectionPill>();
        pastilla.punto = KGUi.Punto(fondo.transform, "Punto", KGTheme.TextoSecundario, 22f);
        pastilla.texto = KGUi.Texto(fondo.transform, "Texto", "", KGTheme.TamPequeno, KGTheme.TextoPrincipal,
            FontStyles.Bold, TextAlignmentOptions.MidlineLeft, false);
        pastilla.Cambiar(Estado.Conectando);
        return pastilla;
    }

    public void Cambiar(Estado nuevo)
    {
        estado = nuevo;
        switch (nuevo)
        {
            case Estado.Conectando:
                punto.color = KGTheme.TextoSecundario;
                texto.text = "Conectando…";
                break;
            case Estado.Conectado:
                punto.color = KGTheme.RiesgoBajo;
                texto.text = "Conectado";
                break;
            default:
                punto.color = KGTheme.RiesgoMedio;
                texto.text = "Modo demo";
                break;
        }
        punto.canvasRenderer.SetAlpha(1f);
    }

    private void Update()
    {
        // El punto parpadea suavemente mientras se conecta
        if (estado != Estado.Conectando) return;
        fase += Time.unscaledDeltaTime * 4f;
        punto.canvasRenderer.SetAlpha(0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(fase)));
    }
}
