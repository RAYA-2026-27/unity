using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Construye un campo de prueba y coloca 11 fichas en una formación 4-3-3.
// El campo puede quedar como hijo del ImageTarget para que Vuforia lo mueva con la imagen.
public class CampoManager : MonoBehaviour
{
    public ApiKneeGuard api;
    public PanelJugador panel;
    public Transform raizCampo;
    public bool construirAlIniciar = true;
    public float anchoCampo = 12f;
    public float largoCampo = 8f;

    private readonly List<GameObject> objetosCreados = new List<GameObject>();

    private void Start()
    {
        if (panel == null) panel = CrearPanelDemo();
        AjustarCamaraDemo();
        if (construirAlIniciar) CargarJugadores();
    }

    private void AjustarCamaraDemo()
    {
        Camera camara = Camera.main;
        if (camara == null) return;
        camara.transform.position = new Vector3(0, 10, -12);
        camara.transform.rotation = Quaternion.Euler(38, 0, 0);
    }

    private PanelJugador CrearPanelDemo()
    {
        GameObject canvasObjeto = new GameObject("Canvas_KneeGuard");
        Canvas canvas = canvasObjeto.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasObjeto.AddComponent<CanvasScaler>();
        canvasObjeto.AddComponent<GraphicRaycaster>();
        TMP_Text instrucciones = CrearTexto(canvasObjeto.transform,
            "KneeGuard · Demo interactiva\nHaz clic en un jugador para consultar su riesgo",
            20, new Vector2(0.03f, 0.88f), new Vector2(0.64f, 0.98f));
        instrucciones.textWrappingMode = TextWrappingModes.Normal;

        GameObject panelObjeto = new GameObject("PanelJugador");
        panelObjeto.transform.SetParent(canvasObjeto.transform, false);
        Image fondo = panelObjeto.AddComponent<Image>();
        fondo.color = new Color(0.035f, 0.05f, 0.08f, 0.94f);
        RectTransform panelRect = panelObjeto.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.67f, 0.06f);
        panelRect.anchorMax = new Vector2(0.96f, 0.94f);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        TMP_Text titulo = CrearTexto(panelObjeto.transform, "KneeGuard", 28, new Vector2(0.08f, 0.82f), new Vector2(0.92f, 0.96f));
        TMP_Text datos = CrearTexto(panelObjeto.transform, "Selecciona un jugador", 19, new Vector2(0.08f, 0.48f), new Vector2(0.92f, 0.80f));
        TMP_Text consejo = CrearTexto(panelObjeto.transform, "", 17, new Vector2(0.08f, 0.12f), new Vector2(0.92f, 0.44f));
        consejo.textWrappingMode = TextWrappingModes.Normal;

        GameObject botonObjeto = new GameObject("BotonConsejo");
        botonObjeto.transform.SetParent(panelObjeto.transform, false);
        Image botonImagen = botonObjeto.AddComponent<Image>();
        botonImagen.color = new Color(0.18f, 0.55f, 0.85f, 1f);
        Button boton = botonObjeto.AddComponent<Button>();
        RectTransform botonRect = botonObjeto.GetComponent<RectTransform>();
        botonRect.anchorMin = new Vector2(0.08f, 0.03f);
        botonRect.anchorMax = new Vector2(0.92f, 0.105f);
        botonRect.offsetMin = Vector2.zero;
        botonRect.offsetMax = Vector2.zero;
        TMP_Text etiqueta = CrearTexto(botonObjeto.transform, "Pedir consejo a la IA", 17, Vector2.zero, Vector2.one);
        etiqueta.alignment = TextAlignmentOptions.Center;

        PanelJugador panelCreado = panelObjeto.AddComponent<PanelJugador>();
        panelCreado.Configurar(api, panelObjeto, datos, consejo, boton);
        return panelCreado;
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
        if (raizCampo == null) raizCampo = transform;
        GameObject campo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        campo.name = "Campo_3D";
        campo.transform.SetParent(raizCampo, false);
        campo.transform.localScale = new Vector3(anchoCampo, 0.2f, largoCampo);
        campo.GetComponent<Renderer>().material.color = new Color(0.13f, 0.45f, 0.22f);
        objetosCreados.Add(campo);

        CrearLinea("Linea_Centro", new Vector3(0, 0.12f, 0), new Vector3(anchoCampo, 0.03f, 0.04f));
        CrearLinea("Linea_Lateral_Izquierda", new Vector3(-anchoCampo / 2f, 0.13f, 0), new Vector3(0.04f, 0.03f, largoCampo));
        CrearLinea("Linea_Lateral_Derecha", new Vector3(anchoCampo / 2f, 0.13f, 0), new Vector3(0.04f, 0.03f, largoCampo));
        CrearLinea("Linea_Fondo_Atras", new Vector3(0, 0.13f, -largoCampo / 2f), new Vector3(anchoCampo, 0.03f, 0.04f));
        CrearLinea("Linea_Fondo_Adelante", new Vector3(0, 0.13f, largoCampo / 2f), new Vector3(anchoCampo, 0.03f, 0.04f));
        CrearLinea("Linea_Area_Atras", new Vector3(0, 0.14f, -2.7f), new Vector3(5.2f, 0.03f, 0.04f));
        CrearLinea("Linea_Area_Adelante", new Vector3(0, 0.14f, 2.7f), new Vector3(5.2f, 0.03f, 0.04f));
    }

    private void CrearLinea(string nombre, Vector3 posicion, Vector3 escala)
    {
        GameObject linea = GameObject.CreatePrimitive(PrimitiveType.Cube);
        linea.name = nombre;
        linea.transform.SetParent(raizCampo, false);
        linea.transform.localPosition = posicion;
        linea.transform.localScale = escala;
        linea.GetComponent<Renderer>().material.color = new Color(0.88f, 0.95f, 0.88f);
        Destroy(linea.GetComponent<Collider>());
        objetosCreados.Add(linea);
    }

    private void CrearFicha(ApiKneeGuard.Jugador jugador, Vector3 posicion)
    {
        GameObject ficha = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ficha.name = "Jugador_" + jugador.nombre.Replace(" ", "_");
        ficha.transform.SetParent(raizCampo, false);
        ficha.transform.localPosition = posicion;
        ficha.transform.localScale = new Vector3(0.55f, 0.65f, 0.55f);
        Color color = ColorSemaforo(jugador.semaforo);
        ficha.GetComponent<Renderer>().material.color = color;

        GameObject etiquetaObjeto = new GameObject("Nombre_" + jugador.nombre.Replace(" ", "_"));
        etiquetaObjeto.transform.SetParent(ficha.transform, false);
        etiquetaObjeto.transform.localPosition = new Vector3(0, 1.35f, 0);
        TextMeshPro etiqueta = etiquetaObjeto.AddComponent<TextMeshPro>();
        etiqueta.text = jugador.nombre;
        etiqueta.fontSize = 0.42f;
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

    private void Limpiar()
    {
        foreach (GameObject objeto in objetosCreados) if (objeto != null) Destroy(objeto);
        objetosCreados.Clear();
    }
}
