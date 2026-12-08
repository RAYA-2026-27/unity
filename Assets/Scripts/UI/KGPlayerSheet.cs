using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Ficha del jugador en una hoja inferior: nombre, nivel de riesgo, decil, lesiones y acceso al asistente de IA.
public class KGPlayerSheet : MonoBehaviour
{
    public event Action<ApiKneeGuard.Jugador> AlPedirConsejo;
    public event Action AlCerrar;

    private KGBottomSheet sheet;
    private ApiKneeGuard.Jugador jugador;

    private Image avatar;
    private TextMeshProUGUI iniciales;
    private TextMeshProUGUI nombre;
    private TextMeshProUGUI detalle;
    private Image pastillaRiesgo;
    private TextMeshProUGUI textoRiesgo;
    private TextMeshProUGUI valorDecil;
    private TextMeshProUGUI valorSimilares;
    private TextMeshProUGUI valorPrevias;
    private TextMeshProUGUI notaPrevias;
    private TextMeshProUGUI valorRecientes;

    public static KGPlayerSheet Crear(Transform padre)
    {
        KGBottomSheet sheet = KGBottomSheet.Crear(padre, "FichaJugador");
        KGPlayerSheet ficha = sheet.gameObject.AddComponent<KGPlayerSheet>();
        ficha.sheet = sheet;
        ficha.Construir(sheet.Contenido);
        sheet.AlCerrar += () => ficha.AlCerrar?.Invoke();
        return ficha;
    }

    private void Construir(RectTransform contenido)
    {
        // Cabecera: avatar + nombre + datos básicos
        RectTransform cabecera = KGUi.Nodo("Cabecera", contenido);
        KGUi.Horizontal(cabecera, 32f, null, TextAnchor.MiddleLeft);
        KGUi.Tamano(cabecera, alto: 150);

        avatar = KGUi.Punto(cabecera, "Avatar", KGTheme.RiesgoBajo, 132f);
        iniciales = KGUi.Texto(avatar.transform, "Iniciales", "", 50f, KGTheme.TextoPrincipal, FontStyles.Bold,
            TextAlignmentOptions.Center, false);
        KGUi.Estirar(iniciales.rectTransform);

        RectTransform textos = KGUi.Nodo("Textos", cabecera);
        KGUi.Vertical(textos, 6f, null, TextAnchor.MiddleLeft);
        KGUi.Tamano(textos, flexibleAncho: 1);
        nombre = KGUi.Texto(textos, "Nombre", "", 54f, KGTheme.TextoPrincipal, FontStyles.Bold,
            TextAlignmentOptions.MidlineLeft, false);
        detalle = KGUi.Texto(textos, "Detalle", "", KGTheme.TamSubtitulo, KGTheme.TextoSecundario, FontStyles.Normal,
            TextAlignmentOptions.MidlineLeft, false);

        // Nivel de riesgo en una pastilla de color
        RectTransform filaRiesgo = KGUi.Nodo("FilaRiesgo", contenido);
        KGUi.Horizontal(filaRiesgo, 16f, null, TextAnchor.MiddleLeft);
        textoRiesgo = KGUi.Pastilla(filaRiesgo, "Riesgo", "", KGTheme.RiesgoBajo, KGTheme.TextoPrincipal, 34f);
        pastillaRiesgo = textoRiesgo.transform.parent.GetComponent<Image>();

        // Rejilla 2 x 2 con los datos del modelo
        RectTransform rejilla = KGUi.Nodo("Datos", contenido);
        var grid = rejilla.gameObject.AddComponent<GridLayoutGroup>();
        float anchoUtil = 1080f - 2 * KGTheme.Margen;
        grid.cellSize = new Vector2((anchoUtil - KGTheme.Espacio) / 2f, 256f);
        grid.spacing = new Vector2(KGTheme.Espacio, KGTheme.Espacio);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        grid.childAlignment = TextAnchor.UpperCenter;
        KGUi.Tamano(rejilla, alto: 256f * 2 + KGTheme.Espacio);

        valorDecil = Dato(rejilla, "Decil de riesgo", out _);
        valorSimilares = Dato(rejilla, "Jugadores similares lesionados", out _);
        valorPrevias = Dato(rejilla, "Lesiones previas", out notaPrevias);
        valorRecientes = Dato(rejilla, "Lesiones en las últimas 2 temporadas", out _);

        TextMeshProUGUI nota = KGUi.Texto(contenido, "Nota",
            "Cifras del modelo KneeGuard a partir de jugadores con un perfil parecido. Es una herramienta de apoyo: no sustituye una valoración médica.",
            KGTheme.TamPequeno - 2f, KGTheme.TextoSecundario);
        nota.alignment = TextAlignmentOptions.TopLeft;

        KGUi.Boton(contenido, "BotonConsejo", "Pedir consejo a la IA", KGTheme.RiesgoAlto, KGTheme.TextoPrincipal,
            () => AlPedirConsejo?.Invoke(jugador));
        KGUi.Boton(contenido, "BotonCerrar", "Cerrar ficha", KGTheme.Tarjeta, KGTheme.TextoPrincipal,
            Cerrar, KGUi.EstiloBoton.Contorno, KGTheme.AltoBotonSecundario);
    }

    private static TextMeshProUGUI Dato(Transform rejilla, string etiqueta, out TextMeshProUGUI nota)
    {
        Image tarjeta = KGUi.Tarjeta(rejilla, "Dato", KGTheme.TarjetaElevada, KGTheme.Borde, 32f, 2f);
        KGUi.Vertical(tarjeta, 8f, KGUi.Relleno(32, 32, 28, 24), TextAnchor.UpperLeft);
        TextMeshProUGUI titulo = KGUi.Texto(tarjeta.transform, "Etiqueta", etiqueta, KGTheme.TamPequeno - 2f,
            KGTheme.TextoSecundario);
        KGUi.Tamano(titulo, alto: 76);
        TextMeshProUGUI valor = KGUi.Texto(tarjeta.transform, "Valor", "", KGTheme.TamValor, KGTheme.TextoPrincipal,
            FontStyles.Bold, TextAlignmentOptions.TopLeft, false);
        nota = KGUi.Texto(tarjeta.transform, "Nota", "", KGTheme.TamPequeno - 4f, KGTheme.TextoSecundario,
            FontStyles.Normal, TextAlignmentOptions.TopLeft, false);
        return valor;
    }

    public void Mostrar(ApiKneeGuard.Jugador nuevo)
    {
        jugador = nuevo;
        Color color = KGTheme.ColorRiesgo(nuevo.semaforo);

        avatar.color = color;
        iniciales.text = KGTheme.Iniciales(nuevo.nombre);
        nombre.text = KGTheme.NombreLimpio(nuevo.nombre);
        detalle.text = KGTheme.NombrePosicion(nuevo.main_position) + " · " + Mathf.FloorToInt(nuevo.age) + " años · " +
                       KGTheme.Valor(nuevo.valor_mercado);

        pastillaRiesgo.color = color;
        textoRiesgo.text = KGTheme.TextoRiesgo(nuevo.semaforo);

        valorDecil.text = nuevo.decil + " <size=60%><color=#A3A2A0>/ 10</color></size>";
        valorDecil.color = color;
        valorSimilares.text = nuevo.de_cada_100 + " <size=60%><color=#A3A2A0>de cada 100</color></size>";

        int previas = Mathf.RoundToInt(nuevo.hist_n_inj);
        int rodilla = Mathf.RoundToInt(nuevo.hist_n_knee);
        int cruzado = Mathf.RoundToInt(nuevo.hist_n_acl);
        valorPrevias.text = previas.ToString();
        notaPrevias.text = rodilla == 0 ? "Ninguna de rodilla"
            : rodilla + " de rodilla" + (cruzado > 0 ? " · " + cruzado + " de cruzado" : "");
        valorRecientes.text = Mathf.RoundToInt(nuevo.last2_n_inj).ToString();

        sheet.Reajustar();
        sheet.Abrir();
    }

    public void Cerrar() => sheet.Cerrar();
}
