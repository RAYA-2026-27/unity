using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Punto de entrada de la app móvil KneeGuard. Construye toda la interfaz (UI 2D, sin geometría 3D):
//   Inicio      -> cabecera, indicador de conexión, campo con el once y leyenda de riesgo
//   Ficha       -> hoja inferior con los datos del jugador (KGPlayerSheet)
//   Asistente   -> hoja inferior con el chat de IA (KGAssistantSheet)
//   Servidor    -> hoja inferior para escribir la IP del portátil (KGServerSheet)
[RequireComponent(typeof(ApiKneeGuard))]
public class KneeGuardApp : MonoBehaviour
{
    public ApiKneeGuard api;

    [Tooltip("Resolución de referencia del Canvas (vertical).")]
    public Vector2 resolucionReferencia = new Vector2(1080, 1920);

    private RectTransform zonaSegura;
    private KGConnectionPill conexion;
    private TextMeshProUGUI subtituloCabecera;
    private KGPitchView campo;
    private KGPlayerSheet ficha;
    private KGAssistantSheet asistente;
    private KGServerSheet ajustes;
    private bool cargandoPlantilla;

    private void Awake()
    {
        if (api == null) api = GetComponent<ApiKneeGuard>();
        ConfigurarPantalla();
        ConfigurarCamara();
        CrearEventSystem();
        ConstruirInterfaz();
    }

    private void Start()
    {
        CargarPlantilla();
    }

    // ------------------------------------------------------------------ configuración

    private static void ConfigurarPantalla()
    {
        Screen.orientation = ScreenOrientation.Portrait;
        Screen.autorotateToPortrait = true;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = false;
        Screen.autorotateToLandscapeRight = false;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;   // que no se apague la pantalla durante la demo
        Application.targetFrameRate = 60;
    }

    private static void ConfigurarCamara()
    {
        Camera camara = Camera.main;
        if (camara == null) return;
        // La interfaz es un Canvas en Screen Space Overlay: la cámara solo pinta el color de fondo
        camara.clearFlags = CameraClearFlags.SolidColor;
        camara.backgroundColor = KGTheme.Fondo;
        camara.cullingMask = 0;
    }

    private static void CrearEventSystem()
    {
        EventSystem existente = FindAnyObjectByType<EventSystem>();
        GameObject objeto = existente != null ? existente.gameObject : new GameObject("EventSystem", typeof(EventSystem));

        // El proyecto usa el Input System nuevo: el módulo antiguo (StandaloneInputModule) no funcionaría
        StandaloneInputModule antiguo = objeto.GetComponent<StandaloneInputModule>();
        if (antiguo != null) Destroy(antiguo);
        InputSystemUIInputModule modulo = objeto.GetComponent<InputSystemUIInputModule>();
        if (modulo == null)
        {
            modulo = objeto.AddComponent<InputSystemUIInputModule>();
            modulo.AssignDefaultActions();
        }
        else if (modulo.actionsAsset == null)
        {
            modulo.AssignDefaultActions();
        }
    }

    // ------------------------------------------------------------------ interfaz

    private void ConstruirInterfaz()
    {
        var objetoCanvas = new GameObject("KneeGuard_UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        objetoCanvas.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = objetoCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = false;
        CanvasScaler escala = objetoCanvas.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = resolucionReferencia;
        escala.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        escala.matchWidthOrHeight = 0f;   // ajuste por ancho: en móviles altos sobra espacio vertical para el campo
        escala.referencePixelsPerUnit = 100f;

        Image fondo = KGUi.Imagen(objetoCanvas.transform, "Fondo", KGTheme.Fondo);
        KGUi.Estirar(fondo.rectTransform);

        zonaSegura = KGUi.Nodo("ZonaSegura", objetoCanvas.transform);
        KGUi.Estirar(zonaSegura);
        zonaSegura.gameObject.AddComponent<KGSafeArea>();

        ConstruirInicio(zonaSegura);

        ficha = KGPlayerSheet.Crear(zonaSegura);
        ficha.AlPedirConsejo += jugador => asistente.Abrir(jugador);
        ficha.AlCerrar += () => Seleccionar(null);

        asistente = KGAssistantSheet.Crear(zonaSegura, api);

        ajustes = KGServerSheet.Crear(zonaSegura, api);
        ajustes.AlCambiarServidor += CargarPlantilla;
    }

    private void ConstruirInicio(RectTransform padre)
    {
        RectTransform inicio = KGUi.Nodo("Inicio", padre);
        KGUi.Estirar(inicio);
        KGUi.Vertical(inicio, 32f, KGUi.Relleno(KGTheme.Margen, KGTheme.Margen, 40f, KGTheme.Margen));

        // Cabecera
        RectTransform cabecera = KGUi.Nodo("Cabecera", inicio);
        KGUi.Horizontal(cabecera, 24f, null, TextAnchor.MiddleLeft);
        KGUi.Tamano(cabecera, alto: 150f);

        RectTransform marca = KGUi.Nodo("Marca", cabecera);
        KGUi.Vertical(marca, 4f, null, TextAnchor.MiddleLeft);
        KGUi.Tamano(marca, flexibleAncho: 1);
        TextMeshProUGUI titulo = KGUi.Texto(marca, "Titulo", "Knee<color=#C8372D>Guard</color>", KGTheme.TamTitulo,
            KGTheme.TextoPrincipal, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, false);
        titulo.characterSpacing = -1f;
        subtituloCabecera = KGUi.Texto(marca, "Subtitulo", "Riesgo de lesión de rodilla", KGTheme.TamPequeno,
            KGTheme.TextoSecundario, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, false);

        conexion = KGConnectionPill.Crear(cabecera, () => ajustes.Abrir());

        // Campo
        campo = KGPitchView.Crear(inicio);

        // Leyenda e instrucciones
        Image leyenda = KGUi.Tarjeta(inicio, "Leyenda", KGTheme.Tarjeta, KGTheme.Borde);
        KGUi.Vertical(leyenda, 22f, KGUi.Relleno(40, 40, 32, 32));
        KGUi.Texto(leyenda.transform, "Instruccion", "Toca un jugador para ver su ficha", KGTheme.TamCuerpo,
            KGTheme.TextoPrincipal, FontStyles.Bold);

        RectTransform chips = KGUi.Nodo("Niveles", leyenda.transform);
        var filaChips = KGUi.Horizontal(chips, 40f, null, TextAnchor.MiddleLeft);
        filaChips.childForceExpandWidth = false;
        ElementoLeyenda(chips, "Alto", KGTheme.RiesgoAlto);
        ElementoLeyenda(chips, "Medio", KGTheme.RiesgoMedio);
        ElementoLeyenda(chips, "Bajo", KGTheme.RiesgoBajo);

        KGUi.Texto(leyenda.transform, "Aviso", "Herramienta de apoyo a la prevención. No sustituye una valoración médica.",
            KGTheme.TamPequeno - 4f, KGTheme.TextoSecundario);
    }

    private static void ElementoLeyenda(Transform padre, string texto, Color color)
    {
        RectTransform elemento = KGUi.Nodo("Nivel" + texto, padre);
        KGUi.Horizontal(elemento, 14f, null, TextAnchor.MiddleLeft);
        KGUi.Punto(elemento, "Punto", color, 30f);
        KGUi.Texto(elemento, "Texto", texto, KGTheme.TamCuerpo - 4f, KGTheme.TextoPrincipal, FontStyles.Normal,
            TextAlignmentOptions.MidlineLeft, false);
    }

    // ------------------------------------------------------------------ datos

    private void CargarPlantilla()
    {
        if (cargandoPlantilla) return;
        cargandoPlantilla = true;
        conexion.Cambiar(KGConnectionPill.Estado.Conectando);
        campo.MostrarMensaje("Cargando plantilla…");

        api.CargarJugadores((jugadores, conectado, error) =>
        {
            cargandoPlantilla = false;
            conexion.Cambiar(conectado ? KGConnectionPill.Estado.Conectado : KGConnectionPill.Estado.Demo);
            subtituloCabecera.text = conectado
                ? "Once de ejemplo · temporada 2024/25"
                : "Jugadores de ejemplo · modo demo";
            if (!string.IsNullOrEmpty(error)) Debug.Log("KneeGuard en modo demo: " + error);

            List<ApiKneeGuard.Jugador> once = ElegirOnce(jugadores ?? new List<ApiKneeGuard.Jugador>());
            Seleccionar(null);
            campo.MostrarJugadores(once, AlPulsarJugador);
        });
    }

    // Monta un 4-3-3 (portero, 4 defensas, 3 medios, 3 delanteros) mezclando niveles de riesgo,
    // para que en el campo se vean los tres colores.
    public static List<ApiKneeGuard.Jugador> ElegirOnce(List<ApiKneeGuard.Jugador> jugadores)
    {
        string[] posiciones = { "Goalkeeper", "Defender", "Defender", "Defender", "Defender",
                                "Midfield", "Midfield", "Midfield", "Attack", "Attack", "Attack" };
        string[] niveles = { "BAJO", "ALTO", "BAJO", "MEDIO", "BAJO",
                             "MEDIO", "BAJO", "ALTO", "BAJO", "ALTO", "MEDIO" };

        var usados = new HashSet<int>();
        var once = new List<ApiKneeGuard.Jugador>();
        for (int i = 0; i < posiciones.Length; i++)
        {
            ApiKneeGuard.Jugador elegido =
                jugadores.FirstOrDefault(j => !usados.Contains(j.player_id) && j.main_position == posiciones[i] && j.semaforo == niveles[i]) ??
                jugadores.FirstOrDefault(j => !usados.Contains(j.player_id) && j.main_position == posiciones[i]) ??
                jugadores.FirstOrDefault(j => !usados.Contains(j.player_id));
            if (elegido == null) break;
            usados.Add(elegido.player_id);
            once.Add(elegido);
        }
        return once;
    }

    // ------------------------------------------------------------------ interacción

    private void AlPulsarJugador(KGPlayerToken token)
    {
        Seleccionar(token);
        ficha.Mostrar(token.Jugador);
    }

    private void Seleccionar(KGPlayerToken token)
    {
        campo.Seleccionar(token);
    }

    private void Update()
    {
        // Botón Atrás de Android (el Input System lo trata como Escape): cierra la hoja de arriba
        Keyboard teclado = Keyboard.current;
        if (teclado != null && teclado.escapeKey.wasPressedThisFrame && !KGBottomSheet.CerrarLaDeArriba())
            Application.Quit();
    }
}
