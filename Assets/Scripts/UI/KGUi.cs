using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Fábrica de piezas de interfaz reutilizables: contenedores, tarjetas, textos, botones y campos de texto.
// Todas las pantallas de KneeGuard se construyen con estas funciones para que el estilo sea coherente.
public static class KGUi
{
    // ---------------------------------------------------------------- básicos

    public static RectTransform Nodo(string nombre, Transform padre)
    {
        var objeto = new GameObject(nombre, typeof(RectTransform));
        objeto.layer = LayerMask.NameToLayer("UI");
        var rect = (RectTransform)objeto.transform;
        rect.SetParent(padre, false);
        return rect;
    }

    public static void Estirar(RectTransform rect, float izquierda = 0, float derecha = 0, float abajo = 0, float arriba = 0)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(izquierda, abajo);
        rect.offsetMax = new Vector2(-derecha, -arriba);
    }

    public static void Anclar(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    public static LayoutElement Tamano(Component componente, float alto = -1, float ancho = -1, float flexibleAlto = -1, float flexibleAncho = -1)
    {
        LayoutElement elemento = componente.GetComponent<LayoutElement>();
        if (elemento == null) elemento = componente.gameObject.AddComponent<LayoutElement>();
        if (alto >= 0) { elemento.minHeight = alto; elemento.preferredHeight = alto; }
        if (ancho >= 0) { elemento.minWidth = ancho; elemento.preferredWidth = ancho; }
        if (flexibleAlto >= 0) elemento.flexibleHeight = flexibleAlto;
        if (flexibleAncho >= 0) elemento.flexibleWidth = flexibleAncho;
        return elemento;
    }

    public static Image Imagen(Transform padre, string nombre, Color color, Sprite sprite = null, float radio = 0f)
    {
        RectTransform rect = Nodo(nombre, padre);
        Image imagen = rect.gameObject.AddComponent<Image>();
        imagen.color = color;
        if (sprite != null) imagen.sprite = sprite;
        if (sprite == KGSprites.Redondeado)
        {
            imagen.type = Image.Type.Sliced;
            imagen.pixelsPerUnitMultiplier = KGSprites.MultiplicadorRadio(radio);
        }
        imagen.raycastTarget = false;
        return imagen;
    }

    // Rectángulo redondeado con borde fino (una imagen exterior del color del borde y otra interior con el relleno).
    public static Image Tarjeta(Transform padre, string nombre, Color relleno, Color borde, float radio = KGTheme.RadioTarjeta, float grosorBorde = 2f)
    {
        Image exterior = Imagen(padre, nombre, borde, KGSprites.Redondeado, radio);
        Image interior = Imagen(exterior.transform, "Relleno", relleno, KGSprites.Redondeado, Mathf.Max(1f, radio - grosorBorde));
        Estirar(interior.rectTransform, grosorBorde, grosorBorde, grosorBorde, grosorBorde);
        Tamano(interior, flexibleAlto: 0).ignoreLayout = true;
        interior.transform.SetAsFirstSibling();
        return exterior;
    }

    public static VerticalLayoutGroup Vertical(Component componente, float espacio, RectOffset relleno = null, TextAnchor alineacion = TextAnchor.UpperLeft)
    {
        var grupo = componente.gameObject.AddComponent<VerticalLayoutGroup>();
        grupo.spacing = espacio;
        grupo.padding = relleno ?? new RectOffset();
        grupo.childAlignment = alineacion;
        grupo.childControlWidth = true;
        grupo.childControlHeight = true;
        grupo.childForceExpandWidth = true;
        grupo.childForceExpandHeight = false;
        return grupo;
    }

    public static HorizontalLayoutGroup Horizontal(Component componente, float espacio, RectOffset relleno = null, TextAnchor alineacion = TextAnchor.MiddleLeft)
    {
        var grupo = componente.gameObject.AddComponent<HorizontalLayoutGroup>();
        grupo.spacing = espacio;
        grupo.padding = relleno ?? new RectOffset();
        grupo.childAlignment = alineacion;
        grupo.childControlWidth = true;
        grupo.childControlHeight = true;
        grupo.childForceExpandWidth = false;
        grupo.childForceExpandHeight = false;
        return grupo;
    }

    public static void AjustarAlto(Component componente)
    {
        var ajuste = componente.gameObject.AddComponent<ContentSizeFitter>();
        ajuste.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ajuste.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
    }

    public static RectOffset Relleno(float todos) => Relleno(todos, todos, todos, todos);

    public static RectOffset Relleno(float izquierda, float derecha, float arriba, float abajo)
    {
        return new RectOffset(Mathf.RoundToInt(izquierda), Mathf.RoundToInt(derecha), Mathf.RoundToInt(arriba), Mathf.RoundToInt(abajo));
    }

    // ---------------------------------------------------------------- texto

    public static TextMeshProUGUI Texto(Transform padre, string nombre, string contenido, float tamano, Color color,
        FontStyles estilo = FontStyles.Normal, TextAlignmentOptions alineacion = TextAlignmentOptions.TopLeft, bool ajustarLineas = true)
    {
        RectTransform rect = Nodo(nombre, padre);
        TextMeshProUGUI texto = rect.gameObject.AddComponent<TextMeshProUGUI>();
        texto.text = contenido;
        texto.fontSize = tamano;
        texto.color = color;
        texto.fontStyle = estilo;
        texto.alignment = alineacion;
        texto.textWrappingMode = ajustarLineas ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        // Truncate en vez de Ellipsis: con LiberationSans SDF, Ellipsis lanza un aviso por cada texto
        // ("The character used for Ellipsis is not available...") y TMP acaba truncando igualmente.
        texto.overflowMode = ajustarLineas ? TextOverflowModes.Overflow : TextOverflowModes.Truncate;
        texto.raycastTarget = false;
        texto.lineSpacing = 4f;
        return texto;
    }

    // ---------------------------------------------------------------- botones

    public enum EstiloBoton { Relleno, Contorno, Texto }

    public static Button Boton(Transform padre, string nombre, string etiqueta, Color colorFondo, Color colorTexto,
        UnityAction alPulsar, EstiloBoton estilo = EstiloBoton.Relleno, float alto = KGTheme.AltoBotonPrincipal,
        float radio = KGTheme.RadioBoton, float tamTexto = KGTheme.TamBoton)
    {
        Image fondo;
        if (estilo == EstiloBoton.Contorno)
        {
            fondo = Tarjeta(padre, nombre, KGTheme.Tarjeta, KGTheme.Borde, radio, 3f);
        }
        else
        {
            fondo = Imagen(padre, nombre, estilo == EstiloBoton.Texto ? new Color(1, 1, 1, 0.001f) : colorFondo,
                KGSprites.Redondeado, radio);
        }
        fondo.raycastTarget = true;
        Tamano(fondo, alto: alto);

        Button boton = fondo.gameObject.AddComponent<Button>();
        boton.targetGraphic = estilo == EstiloBoton.Contorno ? fondo.transform.GetChild(0).GetComponent<Image>() : fondo;
        AplicarEstados(boton);
        if (alPulsar != null) boton.onClick.AddListener(alPulsar);
        fondo.gameObject.AddComponent<KGPressFeedback>();

        TextMeshProUGUI texto = Texto(fondo.transform, "Etiqueta", etiqueta, tamTexto, colorTexto, FontStyles.Bold,
            TextAlignmentOptions.Center, false);
        Estirar(texto.rectTransform, 24, 24, 0, 0);
        return boton;
    }

    // Estados normal / pulsado / resaltado / deshabilitado, como en los botones de Material.
    public static void AplicarEstados(Selectable selectable)
    {
        ColorBlock colores = selectable.colors;
        colores.normalColor = Color.white;
        colores.highlightedColor = new Color(0.93f, 0.93f, 0.93f, 1f);
        colores.pressedColor = new Color(0.76f, 0.76f, 0.76f, 1f);
        colores.selectedColor = Color.white;
        colores.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.5f);
        colores.colorMultiplier = 1f;
        colores.fadeDuration = 0.08f;
        selectable.colors = colores;
        selectable.transition = Selectable.Transition.ColorTint;
        // Sin navegación: en pantallas táctiles evita que un botón se quede "seleccionado".
        selectable.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    public static void TextoBoton(Button boton, string etiqueta)
    {
        TextMeshProUGUI texto = boton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (texto != null) texto.text = etiqueta;
    }

    // ---------------------------------------------------------------- campo de texto

    public static TMP_InputField CampoTexto(Transform padre, string nombre, string placeholder, float alto, bool multilinea)
    {
        Image fondo = Tarjeta(padre, nombre, KGTheme.Fondo, KGTheme.Borde, 32f, 2f);
        fondo.raycastTarget = true;
        Tamano(fondo, alto: alto, flexibleAncho: 1);
        fondo.gameObject.SetActive(false);   // se activa cuando todas las referencias están puestas

        RectTransform area = Nodo("Area", fondo.transform);
        Estirar(area, 36, 36, 18, 18);
        area.gameObject.AddComponent<RectMask2D>();

        TextMeshProUGUI marcador = Texto(area, "Placeholder", placeholder, KGTheme.TamCuerpo, KGTheme.TextoSecundario,
            FontStyles.Normal, TextAlignmentOptions.MidlineLeft, multilinea);
        Estirar(marcador.rectTransform);

        TextMeshProUGUI texto = Texto(area, "Texto", "", KGTheme.TamCuerpo, KGTheme.TextoPrincipal,
            FontStyles.Normal, TextAlignmentOptions.MidlineLeft, multilinea);
        Estirar(texto.rectTransform);

        TMP_InputField campo = fondo.gameObject.AddComponent<TMP_InputField>();
        campo.textViewport = area;
        campo.textComponent = texto;
        campo.placeholder = marcador;
        campo.targetGraphic = fondo.transform.GetChild(0).GetComponent<Image>();
        campo.lineType = multilinea ? TMP_InputField.LineType.MultiLineSubmit : TMP_InputField.LineType.SingleLine;
        campo.caretColor = KGTheme.TextoPrincipal;
        campo.customCaretColor = true;
        campo.caretWidth = 3;
        campo.selectionColor = new Color(KGTheme.RiesgoAlto.r, KGTheme.RiesgoAlto.g, KGTheme.RiesgoAlto.b, 0.35f);
        campo.richText = false;
        AplicarEstados(campo);

        fondo.gameObject.SetActive(true);
        return campo;
    }

    // ---------------------------------------------------------------- piezas pequeñas

    public static Image Punto(Transform padre, string nombre, Color color, float diametro)
    {
        Image punto = Imagen(padre, nombre, color, KGSprites.Circulo);
        Tamano(punto, alto: diametro, ancho: diametro);
        return punto;
    }

    // Etiqueta con fondo de color (por ejemplo, "Riesgo alto").
    public static TextMeshProUGUI Pastilla(Transform padre, string nombre, string texto, Color fondo, Color colorTexto, float tamTexto = KGTheme.TamPequeno)
    {
        Image imagen = Imagen(padre, nombre, fondo, KGSprites.Redondeado, 999f);
        imagen.pixelsPerUnitMultiplier = KGSprites.MultiplicadorRadio(30f);
        Horizontal(imagen, 0, Relleno(32, 32, 12, 12), TextAnchor.MiddleCenter);
        TextMeshProUGUI etiqueta = Texto(imagen.transform, "Texto", texto, tamTexto, colorTexto, FontStyles.Bold,
            TextAlignmentOptions.Center, false);
        // Sin ContentSizeFitter: la pastilla debe ir dentro de una fila (Horizontal) que use su tamaño preferido.
        Tamano(imagen, flexibleAncho: 0);
        return etiqueta;
    }

    public static void Separador(Transform padre, float alto = 2f)
    {
        Image linea = Imagen(padre, "Separador", KGTheme.Borde);
        Tamano(linea, alto: alto);
    }

    // Asa del bottom sheet (la rayita gris de arriba).
    public static void Asa(Transform padre)
    {
        RectTransform fila = Nodo("Asa", padre);
        Tamano(fila, alto: 12);
        Image asa = Imagen(fila, "Barra", KGTheme.Borde, KGSprites.Redondeado, 6f);
        asa.rectTransform.anchorMin = asa.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        asa.rectTransform.sizeDelta = new Vector2(120, 12);
    }

    public static T Componente<T>(GameObject objeto) where T : Component
    {
        T existente = objeto.GetComponent<T>();
        return existente != null ? existente : objeto.AddComponent<T>();
    }

    public static void Ejecutar(Action accion)
    {
        try { accion?.Invoke(); }
        catch (Exception e) { Debug.LogException(e); }
    }
}
