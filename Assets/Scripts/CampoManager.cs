using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Construye un campo de prueba y coloca 11 fichas en una formación 4-3-3.
// Construye una demo 3D interactiva que después puede integrarse en una escena AR.
public class CampoManager : MonoBehaviour
{
    public ApiKneeGuard api;
    public PanelJugador panel;
    public Transform raizCampo;
    public bool construirAlIniciar = true;
    public float anchoCampo = 12f;
    public float largoCampo = 8f;

    private readonly List<GameObject> objetosCreados = new List<GameObject>();
    private RectTransform campoUiRect;
    private Sprite spriteCirculo;

    private void Start()
    {
        CrearEventSystemSiFalta();
        if (panel == null) panel = CrearPanelDemo();
        AjustarCamaraDemo();
        if (construirAlIniciar) CargarJugadores();
    }

    private void CrearEventSystemSiFalta()
    {
        if (EventSystem.current != null) return;
        GameObject objeto = new GameObject("EventSystem");
        objeto.AddComponent<EventSystem>();
        objeto.AddComponent<InputSystemUIInputModule>();
    }

    private void AjustarCamaraDemo()
    {
        Camera camara = Camera.main;
        if (camara == null) return;
        camara.clearFlags = CameraClearFlags.SolidColor;
        camara.backgroundColor = ColorHex("171614");
        camara.fieldOfView = 52f;
        float aspecto = Screen.height > 0 ? (float)Screen.width / Screen.height : 0.5625f;
        // En móviles estrechos ajustamos el encuadre sin hacer el campo diminuto.
        float distancia = Mathf.Lerp(14f, 10.5f, Mathf.InverseLerp(0.45f, 0.75f, aspecto));
        camara.transform.position = new Vector3(0, 9.5f, -distancia);
        camara.transform.rotation = Quaternion.Euler(38, 0, 0);
        if (camara.GetComponent<PhysicsRaycaster>() == null) camara.gameObject.AddComponent<PhysicsRaycaster>();
    }

    private PanelJugador CrearPanelDemo()
    {
        GameObject canvasObjeto = new GameObject("Canvas_KneeGuard");
        Canvas canvas = canvasObjeto.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler escala = canvasObjeto.AddComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1080, 1920);
        escala.matchWidthOrHeight = 0.5f;
        canvasObjeto.AddComponent<GraphicRaycaster>();
        CrearCampoInterfaz(canvasObjeto.transform);
        TMP_Text instrucciones = CrearTexto(canvasObjeto.transform,
            "KneeGuard", 38, new Vector2(0.08f, 0.87f), new Vector2(0.55f, 0.95f));
        instrucciones.fontWeight = FontWeight.SemiBold;
        instrucciones.textWrappingMode = TextWrappingModes.Normal;

        TMP_Text estado = CrearTexto(canvasObjeto.transform,
            "<color=#49DF82>●</color> " + (api != null && api.modoDemo ? "Demo local" : "Conectado"),
            22, new Vector2(0.58f, 0.87f), new Vector2(0.92f, 0.95f));
        estado.alignment = TextAlignmentOptions.Right;

        GameObject leyenda = new GameObject("LeyendaRiesgo");
        leyenda.transform.SetParent(canvasObjeto.transform, false);
        Image leyendaImagen = leyenda.AddComponent<Image>();
        leyendaImagen.color = ColorHex("21201D");
        AñadirBorde(leyenda);
        RectTransform leyendaRect = leyenda.GetComponent<RectTransform>();
        leyendaRect.anchorMin = new Vector2(0.04f, 0.03f);
        leyendaRect.anchorMax = new Vector2(0.96f, 0.20f);
        leyendaRect.offsetMin = Vector2.zero;
        leyendaRect.offsetMax = Vector2.zero;
        TMP_Text instruccion = CrearTexto(leyenda.transform, "Toca un jugador para ver su ficha", 28,
            new Vector2(0.07f, 0.58f), new Vector2(0.93f, 0.88f));
        instruccion.fontWeight = FontWeight.SemiBold;
        CrearChip(leyenda.transform, "Alto", "C8372D", new Vector2(0.07f, 0.28f), new Vector2(0.32f, 0.51f));
        CrearChip(leyenda.transform, "Medio", "D4900F", new Vector2(0.37f, 0.28f), new Vector2(0.64f, 0.51f));
        CrearChip(leyenda.transform, "Bajo", "2F9E66", new Vector2(0.69f, 0.28f), new Vector2(0.93f, 0.51f));
        TMP_Text aviso = CrearTexto(leyenda.transform, "Herramienta de apoyo, no un diagnóstico médico.", 13,
            new Vector2(0.07f, 0.07f), new Vector2(0.93f, 0.22f));
        aviso.color = ColorHex("A3A2A0");

        GameObject panelObjeto = new GameObject("PanelJugador");
        panelObjeto.transform.SetParent(canvasObjeto.transform, false);
        Image fondo = panelObjeto.AddComponent<Image>();
        fondo.color = ColorHex("21201D");
        AñadirBorde(panelObjeto);
        RectTransform panelRect = panelObjeto.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.04f, 0.25f);
        panelRect.anchorMax = new Vector2(0.96f, 0.82f);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        TMP_Text datos = CrearTexto(panelObjeto.transform, "Selecciona un jugador", 30, new Vector2(0.08f, 0.42f), new Vector2(0.92f, 0.90f));
        TMP_Text consejo = CrearTexto(panelObjeto.transform, "", 21, new Vector2(0.08f, 0.17f), new Vector2(0.92f, 0.38f));
        consejo.textWrappingMode = TextWrappingModes.Normal;

        GameObject botonObjeto = new GameObject("BotonConsejo");
        botonObjeto.transform.SetParent(panelObjeto.transform, false);
        Image botonImagen = botonObjeto.AddComponent<Image>();
        botonImagen.color = ColorHex("C8372D");
        AñadirBorde(botonObjeto);
        Button boton = botonObjeto.AddComponent<Button>();
        RectTransform botonRect = botonObjeto.GetComponent<RectTransform>();
        botonRect.anchorMin = new Vector2(0.08f, 0.06f);
        botonRect.anchorMax = new Vector2(0.92f, 0.15f);
        botonRect.offsetMin = Vector2.zero;
        botonRect.offsetMax = Vector2.zero;
        TMP_Text etiqueta = CrearTexto(botonObjeto.transform, "Pedir consejo a la IA", 22, Vector2.zero, Vector2.one);
        etiqueta.alignment = TextAlignmentOptions.Center;
        etiqueta.fontWeight = FontWeight.SemiBold;

        PanelJugador panelCreado = panelObjeto.AddComponent<PanelJugador>();
        panelCreado.Configurar(api, panelObjeto, datos, consejo, boton);

        GameObject cerrarObjeto = new GameObject("CerrarFicha");
        cerrarObjeto.transform.SetParent(panelObjeto.transform, false);
        Image cerrarImagen = cerrarObjeto.AddComponent<Image>();
        cerrarImagen.color = ColorHex("21201D");
        AñadirBorde(cerrarObjeto);
        Button cerrar = cerrarObjeto.AddComponent<Button>();
        RectTransform cerrarRect = cerrarObjeto.GetComponent<RectTransform>();
        cerrarRect.anchorMin = new Vector2(0.82f, 0.88f);
        cerrarRect.anchorMax = new Vector2(0.92f, 0.96f);
        cerrarRect.offsetMin = Vector2.zero;
        cerrarRect.offsetMax = Vector2.zero;
        TMP_Text cerrarTexto = CrearTexto(cerrarObjeto.transform, "×", 25, Vector2.zero, Vector2.one);
        cerrarTexto.alignment = TextAlignmentOptions.Center;
        cerrar.onClick.AddListener(panelCreado.CerrarFicha);
        return panelCreado;
    }

    private void CrearCampoInterfaz(Transform canvasRaiz)
    {
        GameObject campo = new GameObject("Campo_Interfaz");
        campo.transform.SetParent(canvasRaiz, false);
        Image fondo = campo.AddComponent<Image>();
        fondo.color = ColorHex("2F7F50");
        AñadirBorde(campo);
        campoUiRect = campo.GetComponent<RectTransform>();
        campoUiRect.anchorMin = new Vector2(0.06f, 0.235f);
        campoUiRect.anchorMax = new Vector2(0.94f, 0.84f);
        campoUiRect.offsetMin = Vector2.zero;
        campoUiRect.offsetMax = Vector2.zero;
        CrearLineaInterfaz(campo.transform, new Vector2(0.5f, 0.5f), new Vector2(1f, 0.006f));
        CrearLineaInterfaz(campo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.006f, 1f));
        CrearLineaInterfaz(campo.transform, new Vector2(0.5f, 0.72f), new Vector2(0.38f, 0.006f));
        CrearLineaInterfaz(campo.transform, new Vector2(0.5f, 0.28f), new Vector2(0.38f, 0.006f));
        CrearLineaInterfaz(campo.transform, new Vector2(0.5f, 0.72f), new Vector2(0.006f, 0.22f));
        CrearLineaInterfaz(campo.transform, new Vector2(0.5f, 0.28f), new Vector2(0.006f, 0.22f));
        GameObject circulo = new GameObject("CirculoCentral");
        circulo.transform.SetParent(campo.transform, false);
        Image imagen = circulo.AddComponent<Image>();
        imagen.color = new Color(1f, 1f, 1f, 0.9f);
        imagen.sprite = ObtenerSpriteCirculo();
        RectTransform rect = circulo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.39f, 0.39f);
        rect.anchorMax = new Vector2(0.61f, 0.61f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void CrearLineaInterfaz(Transform padre, Vector2 centro, Vector2 tamano)
    {
        GameObject linea = new GameObject("LineaCampo");
        linea.transform.SetParent(padre, false);
        Image imagen = linea.AddComponent<Image>();
        imagen.color = new Color(1f, 1f, 1f, 0.82f);
        RectTransform rect = linea.GetComponent<RectTransform>();
        rect.anchorMin = centro - tamano * 0.5f;
        rect.anchorMax = centro + tamano * 0.5f;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private Sprite ObtenerSpriteCirculo()
    {
        if (spriteCirculo != null) return spriteCirculo;
        Texture2D textura = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        Color[] pixeles = new Color[64 * 64];
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
        {
            float dx = x - 31.5f;
            float dy = y - 31.5f;
            pixeles[y * 64 + x] = dx * dx + dy * dy <= 31.5f * 31.5f ? Color.white : Color.clear;
        }
        textura.SetPixels(pixeles);
        textura.Apply();
        spriteCirculo = Sprite.Create(textura, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
        return spriteCirculo;
    }

    private TMP_Text CrearTexto(Transform padre, string contenido, float tamano, Vector2 minimo, Vector2 maximo)
    {
        GameObject textoObjeto = new GameObject("Texto");
        textoObjeto.transform.SetParent(padre, false);
        TMP_Text texto = textoObjeto.AddComponent<TextMeshProUGUI>();
        texto.text = contenido;
        texto.fontSize = tamano;
        texto.color = Color.white;
        texto.alignment = TextAlignmentOptions.TopLeft;
        texto.font = TMP_Settings.defaultFontAsset;
        RectTransform rect = textoObjeto.GetComponent<RectTransform>();
        rect.anchorMin = minimo;
        rect.anchorMax = maximo;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return texto;
    }

    private void CrearChip(Transform padre, string texto, string color, Vector2 minimo, Vector2 maximo)
    {
        GameObject chip = new GameObject("Chip_" + texto);
        chip.transform.SetParent(padre, false);
        Image imagen = chip.AddComponent<Image>();
        imagen.color = ColorHex("171614");
        AñadirBorde(chip);
        RectTransform rect = chip.GetComponent<RectTransform>();
        rect.anchorMin = minimo;
        rect.anchorMax = maximo;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        TMP_Text etiqueta = CrearTexto(chip.transform, "<color=#" + color + ">●</color>  " + texto, 20,
            new Vector2(0.10f, 0.05f), new Vector2(0.92f, 0.95f));
        etiqueta.alignment = TextAlignmentOptions.Center;
    }

    private void AñadirBorde(GameObject objeto)
    {
        Outline borde = objeto.AddComponent<Outline>();
        borde.effectColor = ColorHex("444342");
        borde.effectDistance = new Vector2(1.5f, 1.5f);
    }

    private Color ColorHex(string valor)
    {
        ColorUtility.TryParseHtmlString("#" + valor, out Color color);
        return color;
    }

    public void CargarJugadores()
    {
        if (api == null) api = GetComponent<ApiKneeGuard>();
        if (api == null) return;
        api.ObtenerJugadores(RecibirJugadores);
    }

    private void RecibirJugadores(List<ApiKneeGuard.Jugador> jugadores, string error)
    {
        if (!string.IsNullOrEmpty(error))
        {
            Debug.LogError("KneeGuard: " + error);
            return;
        }
        Limpiar();
        CrearCampo();

        List<ApiKneeGuard.Jugador> seleccionados = SeleccionarFormacion(jugadores);
        for (int i = 0; i < seleccionados.Count; i++) CrearFicha(seleccionados[i], Posicion(i));
    }

    private List<ApiKneeGuard.Jugador> SeleccionarFormacion(List<ApiKneeGuard.Jugador> todos)
    {
        string[] posiciones = { "Goalkeeper", "Defender", "Defender", "Defender", "Defender",
            "Midfield", "Midfield", "Midfield", "Attack", "Attack", "Attack" };
        List<ApiKneeGuard.Jugador> resultado = new List<ApiKneeGuard.Jugador>();
        List<ApiKneeGuard.Jugador> restantes = new List<ApiKneeGuard.Jugador>(todos);

        foreach (string posicion in posiciones)
        {
            ApiKneeGuard.Jugador encontrado = restantes.Find(j => j.main_position == posicion);
            if (encontrado == null && restantes.Count > 0) encontrado = restantes[0];
            if (encontrado == null) break;
            resultado.Add(encontrado);
            restantes.Remove(encontrado);
        }
        return resultado;
    }

    private Vector3 Posicion(int indice)
    {
        Vector3[] posiciones = {
            new Vector3(0, 0.65f, -3.2f),
            new Vector3(-4.2f, 0.65f, -1.7f), new Vector3(-1.4f, 0.65f, -1.7f),
            new Vector3(1.4f, 0.65f, -1.7f), new Vector3(4.2f, 0.65f, -1.7f),
            new Vector3(-3.2f, 0.65f, 0f), new Vector3(0, 0.65f, 0f), new Vector3(3.2f, 0.65f, 0f),
            new Vector3(-3.2f, 0.65f, 2.3f), new Vector3(0, 0.65f, 2.8f), new Vector3(3.2f, 0.65f, 2.3f)
        };
        return posiciones[Mathf.Min(indice, posiciones.Length - 1)];
    }

    private void CrearCampo()
    {
        // El campo principal se dibuja como interfaz 2D para que sea nítido y táctil en móvil.
    }

    private void CrearLinea(string nombre, Vector3 posicion, Vector3 escala)
    {
        GameObject linea = GameObject.CreatePrimitive(PrimitiveType.Cube);
        linea.name = nombre;
        linea.transform.SetParent(raizCampo, false);
        linea.transform.localPosition = posicion;
        linea.transform.localScale = escala;
        linea.GetComponent<Renderer>().sharedMaterial = CrearMaterial(ColorHex("E8F4EA"));
        Destroy(linea.GetComponent<Collider>());
        objetosCreados.Add(linea);
    }

    private void CrearFicha(ApiKneeGuard.Jugador jugador, Vector3 posicion)
    {
        if (campoUiRect != null)
        {
            CrearFichaInterfaz(jugador, posicion);
            return;
        }
        GameObject ficha = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ficha.name = "Jugador_" + jugador.nombre.Replace(" ", "_");
        ficha.transform.SetParent(raizCampo, false);
        ficha.transform.localPosition = posicion;
        ficha.transform.localScale = new Vector3(0.72f, 0.72f, 0.72f);
        Color color = ColorSemaforo(jugador.semaforo);
        ficha.GetComponent<Renderer>().sharedMaterial = CrearMaterial(color);

        GameObject etiquetaObjeto = new GameObject("Nombre_" + jugador.nombre.Replace(" ", "_"));
        etiquetaObjeto.transform.SetParent(ficha.transform, false);
        etiquetaObjeto.transform.localPosition = new Vector3(0, 1.35f, 0);
        TextMeshPro etiqueta = etiquetaObjeto.AddComponent<TextMeshPro>();
        etiqueta.text = jugador.nombre;
        etiqueta.fontSize = 0.52f;
        etiqueta.alignment = TextAlignmentOptions.Center;
        etiqueta.color = Color.white;
        etiqueta.outlineWidth = 0.2f;
        etiqueta.outlineColor = Color.black;

        JugadorFicha componente = ficha.AddComponent<JugadorFicha>();
        componente.Configurar(jugador, panel);

        GameObject calor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        calor.name = "MapaCalor_" + jugador.nombre.Replace(" ", "_");
        calor.transform.SetParent(ficha.transform, false);
        calor.transform.localPosition = new Vector3(0, -0.75f, 0);
        calor.transform.localScale = new Vector3(1.9f, 0.04f, 1.9f);
        Destroy(calor.GetComponent<Collider>());
        MapaCalor mapa = calor.AddComponent<MapaCalor>();
        mapa.Configurar(color, 0.2f + jugador.score * 0.5f);
        objetosCreados.Add(ficha);
    }

    private void CrearFichaInterfaz(ApiKneeGuard.Jugador jugador, Vector3 posicion)
    {
        GameObject ficha = new GameObject("JugadorUI_" + jugador.nombre.Replace(" ", "_"));
        ficha.transform.SetParent(campoUiRect, false);
        Image imagen = ficha.AddComponent<Image>();
        imagen.color = ColorSemaforo(jugador.semaforo);
        imagen.sprite = ObtenerSpriteCirculo();
        Button boton = ficha.AddComponent<Button>();
        ColorBlock colores = boton.colors;
        colores.highlightedColor = Color.Lerp(imagen.color, Color.white, 0.3f);
        colores.pressedColor = Color.Lerp(imagen.color, Color.black, 0.25f);
        boton.colors = colores;
        RectTransform rect = ficha.GetComponent<RectTransform>();
        float x = Mathf.InverseLerp(-4.8f, 4.8f, posicion.x);
        float y = Mathf.InverseLerp(-3.5f, 3.5f, posicion.z);
        rect.anchorMin = new Vector2(x - 0.055f, y - 0.055f);
        rect.anchorMax = new Vector2(x + 0.055f, y + 0.055f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        TMP_Text etiqueta = CrearTexto(ficha.transform, jugador.nombre.Split(' ')[0], 17,
            new Vector2(-0.65f, -0.75f), new Vector2(1.65f, -0.05f));
        etiqueta.alignment = TextAlignmentOptions.Center;
        etiqueta.fontWeight = FontWeight.SemiBold;
        etiqueta.textWrappingMode = TextWrappingModes.NoWrap;
        boton.onClick.AddListener(() => panel.Mostrar(jugador));
        objetosCreados.Add(ficha);
    }

    private Color ColorSemaforo(string semaforo)
    {
        if (semaforo == "ALTO") return Hex("C8372D");
        if (semaforo == "MEDIO") return Hex("D4900F");
        return Hex("2F9E66");
    }

    private Color Hex(string valor)
    {
        ColorUtility.TryParseHtmlString("#" + valor, out Color color);
        return color;
    }

    private Material CrearMaterial(Color color)
    {
        // UI/Default es un shader sin iluminación que Unity incluye siempre en el APK.
        // Evita el material magenta cuando el shader Lit de URP se elimina por stripping.
        Shader shader = Shader.Find("UI/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        return material;
    }

    private void Limpiar()
    {
        foreach (GameObject objeto in objetosCreados) if (objeto != null) Destroy(objeto);
        objetosCreados.Clear();
    }
}
