using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Campo de fútbol 2D dibujado con imágenes de UI (sin geometría 3D) y los 11 jugadores encima en un 4-3-3.
public class KGPitchView : MonoBehaviour
{
    // Proporción real de un campo: 68 m de ancho por 105 m de largo
    private const float Proporcion = 68f / 105f;
    private const float Grosor = 4f;

    // Posiciones del 4-3-3 (x, y) dentro del campo; la portería propia está abajo
    private static readonly Vector2[] Portero = { new Vector2(0.5f, 0.1f) };
    private static readonly Vector2[] Defensas = { new Vector2(0.13f, 0.31f), new Vector2(0.38f, 0.25f), new Vector2(0.62f, 0.25f), new Vector2(0.87f, 0.31f) };
    private static readonly Vector2[] Medios = { new Vector2(0.22f, 0.53f), new Vector2(0.5f, 0.5f), new Vector2(0.78f, 0.53f) };
    private static readonly Vector2[] Delanteros = { new Vector2(0.18f, 0.77f), new Vector2(0.5f, 0.8f), new Vector2(0.82f, 0.77f) };

    private RectTransform capaJugadores;
    private TextMeshProUGUI mensaje;
    private readonly List<KGPlayerToken> tokens = new List<KGPlayerToken>();

    public static KGPitchView Crear(Transform padre)
    {
        // Contenedor flexible que ocupa el espacio libre; el campo se encaja dentro manteniendo su proporción
        RectTransform contenedor = KGUi.Nodo("CampoContenedor", padre);
        KGUi.Tamano(contenedor, flexibleAlto: 1, flexibleAncho: 1);

        RectTransform campo = KGUi.Nodo("Campo", contenedor);
        KGUi.Estirar(campo);
        var ajuste = campo.gameObject.AddComponent<AspectRatioFitter>();
        ajuste.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        ajuste.aspectRatio = Proporcion;

        KGPitchView vista = campo.gameObject.AddComponent<KGPitchView>();
        vista.DibujarCesped(campo);
        vista.capaJugadores = KGUi.Nodo("Jugadores", campo);
        KGUi.Estirar(vista.capaJugadores);

        vista.mensaje = KGUi.Texto(campo, "Mensaje", "", KGTheme.TamCuerpo, KGTheme.TextoPrincipal, FontStyles.Bold,
            TextAlignmentOptions.Center);
        KGUi.Estirar(vista.mensaje.rectTransform, 80, 80, 0, 0);
        return vista;
    }

    private void DibujarCesped(RectTransform campo)
    {
        Image cesped = KGUi.Imagen(campo, "Cesped", KGTheme.CespedClaro, KGSprites.Redondeado, KGTheme.RadioTarjeta);
        KGUi.Estirar(cesped.rectTransform);
        cesped.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        Transform c = cesped.transform;

        // Franjas de corte del césped
        const int franjas = 10;
        for (int i = 0; i < franjas; i += 2)
        {
            Image franja = KGUi.Imagen(c, "Franja", KGTheme.CespedOscuro);
            KGUi.Anclar(franja.rectTransform, new Vector2(0f, i / (float)franjas), new Vector2(1f, (i + 1) / (float)franjas));
        }

        const float mx = 0.05f, my = 0.035f;
        // Banda exterior y línea de medio campo
        Rectangulo(c, new Vector2(mx, my), new Vector2(1 - mx, 1 - my));
        Linea(c, new Vector2(mx, 0.5f), new Vector2(1 - mx, 0.5f));

        // Círculo central y punto central
        Image circulo = KGUi.Imagen(c, "CirculoCentral", KGTheme.LineaCampo, KGSprites.Anillo);
        RectTransform rc = circulo.rectTransform;
        rc.anchorMin = new Vector2(0.36f, 0.5f);
        rc.anchorMax = new Vector2(0.64f, 0.5f);
        rc.offsetMin = rc.offsetMax = Vector2.zero;
        var cuadrado = circulo.gameObject.AddComponent<AspectRatioFitter>();
        cuadrado.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
        cuadrado.aspectRatio = 1f;
        Punto(c, new Vector2(0.5f, 0.5f), 16f);

        // Áreas, áreas pequeñas y puntos de penalti (abajo y arriba)
        foreach (bool arriba in new[] { false, true })
        {
            float y0 = arriba ? 1 - my : my;
            float s = arriba ? -1f : 1f;
            Rectangulo(c, new Vector2(0.2f, Mathf.Min(y0, y0 + s * 0.16f)), new Vector2(0.8f, Mathf.Max(y0, y0 + s * 0.16f)));
            Rectangulo(c, new Vector2(0.36f, Mathf.Min(y0, y0 + s * 0.06f)), new Vector2(0.64f, Mathf.Max(y0, y0 + s * 0.06f)));
            Punto(c, new Vector2(0.5f, y0 + s * 0.11f), 12f);
            // Portería, por fuera de la línea de fondo
            Image porteria = KGUi.Imagen(c, "Porteria", KGTheme.LineaCampo);
            RectTransform rp = porteria.rectTransform;
            rp.anchorMin = new Vector2(0.44f, y0);
            rp.anchorMax = new Vector2(0.56f, y0);
            rp.pivot = new Vector2(0.5f, arriba ? 0f : 1f);
            rp.sizeDelta = new Vector2(0f, 10f);
            rp.anchoredPosition = Vector2.zero;
        }
    }

    private static void Linea(Transform padre, Vector2 a, Vector2 b)
    {
        Image linea = KGUi.Imagen(padre, "Linea", KGTheme.LineaCampo);
        RectTransform r = linea.rectTransform;
        r.anchorMin = Vector2.Min(a, b);
        r.anchorMax = Vector2.Max(a, b);
        r.offsetMin = new Vector2(-Grosor / 2f, -Grosor / 2f);
        r.offsetMax = new Vector2(Grosor / 2f, Grosor / 2f);
    }

    private static void Rectangulo(Transform padre, Vector2 min, Vector2 max)
    {
        Linea(padre, new Vector2(min.x, min.y), new Vector2(max.x, min.y));
        Linea(padre, new Vector2(min.x, max.y), new Vector2(max.x, max.y));
        Linea(padre, new Vector2(min.x, min.y), new Vector2(min.x, max.y));
        Linea(padre, new Vector2(max.x, min.y), new Vector2(max.x, max.y));
    }

    private static void Punto(Transform padre, Vector2 posicion, float diametro)
    {
        Image punto = KGUi.Imagen(padre, "Punto", KGTheme.LineaCampo, KGSprites.Circulo);
        punto.rectTransform.anchorMin = punto.rectTransform.anchorMax = posicion;
        punto.rectTransform.sizeDelta = new Vector2(diametro, diametro);
    }

    // ------------------------------------------------------------------ jugadores

    public void MostrarMensaje(string texto)
    {
        mensaje.text = texto;
        mensaje.gameObject.SetActive(!string.IsNullOrEmpty(texto));
    }

    // Coloca el once en el 4-3-3. 'once' debe venir ordenado: portero, 4 defensas, 3 medios, 3 delanteros.
    public void MostrarJugadores(IList<ApiKneeGuard.Jugador> once, Action<KGPlayerToken> alPulsar)
    {
        foreach (KGPlayerToken token in tokens)
            if (token != null) Destroy(token.gameObject);
        tokens.Clear();

        var posiciones = new List<Vector2>();
        posiciones.AddRange(Portero);
        posiciones.AddRange(Defensas);
        posiciones.AddRange(Medios);
        posiciones.AddRange(Delanteros);

        for (int i = 0; i < once.Count && i < posiciones.Count; i++)
            tokens.Add(KGPlayerToken.Crear(capaJugadores, once[i], posiciones[i], alPulsar));

        MostrarMensaje(once.Count == 0 ? "No hay jugadores para mostrar." : "");
    }

    public void Seleccionar(KGPlayerToken seleccionado)
    {
        foreach (KGPlayerToken token in tokens)
            if (token != null) token.MarcarSeleccionado(token == seleccionado);
    }
}
