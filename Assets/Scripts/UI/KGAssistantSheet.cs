using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Asistente de IA en una hoja inferior: conversación, campo de texto, botón de enviar, estado de carga y errores.
// Llama a POST /chat a través de ApiKneeGuard; en modo demo devuelve una respuesta de ejemplo.
public class KGAssistantSheet : MonoBehaviour
{
    private const string PreguntaEjercicios = "¿Qué ejercicios de prevención recomiendas para este jugador?";
    private const string PreguntaRiesgo = "¿Por qué tiene este nivel de riesgo y qué debería vigilar el preparador físico?";

    private ApiKneeGuard api;
    private KGBottomSheet sheet;
    private RectTransform zonaSegura;
    private Canvas canvas;

    private TextMeshProUGUI subtitulo;
    private LayoutElement altoMensajes;
    private ScrollRect scroll;
    private RectTransform listaMensajes;
    private TMP_InputField campo;
    private Button botonEnviar;
    private Button[] sugerencias;

    private ApiKneeGuard.Jugador jugador;
    private readonly Dictionary<int, List<ApiKneeGuard.MensajeChat>> historiales = new Dictionary<int, List<ApiKneeGuard.MensajeChat>>();
    private bool cargando;
    private int peticionActual;
    private TextMeshProUGUI textoCargando;
    private GameObject burbujaCargando;
    private Coroutine animacionPuntos;
    private float ultimoTeclado = -1f;

    public static KGAssistantSheet Crear(Transform zonaSegura, ApiKneeGuard api)
    {
        KGBottomSheet sheet = KGBottomSheet.Crear(zonaSegura, "AsistenteIA");
        KGAssistantSheet asistente = sheet.gameObject.AddComponent<KGAssistantSheet>();
        asistente.api = api;
        asistente.sheet = sheet;
        asistente.zonaSegura = (RectTransform)zonaSegura;
        asistente.canvas = zonaSegura.GetComponentInParent<Canvas>();
        asistente.Construir(sheet.Contenido);
        sheet.AlCerrar += asistente.AlCerrarHoja;
        return asistente;
    }

    private void Construir(RectTransform contenido)
    {
        // Cabecera: título, jugador y botón de cerrar
        RectTransform cabecera = KGUi.Nodo("Cabecera", contenido);
        KGUi.Horizontal(cabecera, 24f, null, TextAnchor.MiddleLeft);
        RectTransform textos = KGUi.Nodo("Textos", cabecera);
        KGUi.Vertical(textos, 4f, null, TextAnchor.MiddleLeft);
        KGUi.Tamano(textos, flexibleAncho: 1);
        KGUi.Texto(textos, "Titulo", "Asistente IA", 52f, KGTheme.TextoPrincipal, FontStyles.Bold,
            TextAlignmentOptions.MidlineLeft, false);
        subtitulo = KGUi.Texto(textos, "Subtitulo", "", KGTheme.TamPequeno, KGTheme.TextoSecundario, FontStyles.Normal,
            TextAlignmentOptions.MidlineLeft, false);
        Button cerrar = KGUi.Boton(cabecera, "Cerrar", "Cerrar", KGTheme.Tarjeta, KGTheme.TextoPrincipal, Cerrar,
            KGUi.EstiloBoton.Contorno, 96f, 48f, KGTheme.TamPequeno);
        KGUi.Tamano(cerrar, ancho: 220f);

        // Conversación con scroll
        Image marco = KGUi.Tarjeta(contenido, "Conversacion", KGTheme.Fondo, KGTheme.Borde, 36f, 2f);
        altoMensajes = KGUi.Tamano(marco, alto: 700f);
        RectTransform visor = KGUi.Nodo("Visor", marco.transform);
        KGUi.Estirar(visor, 4, 4, 4, 4);
        visor.gameObject.AddComponent<RectMask2D>();
        Image zonaToque = visor.gameObject.AddComponent<Image>();   // permite arrastrar en los huecos
        zonaToque.color = new Color(0, 0, 0, 0.001f);

        listaMensajes = KGUi.Nodo("Mensajes", visor);
        listaMensajes.anchorMin = new Vector2(0f, 1f);
        listaMensajes.anchorMax = new Vector2(1f, 1f);
        listaMensajes.pivot = new Vector2(0.5f, 1f);
        listaMensajes.offsetMin = listaMensajes.offsetMax = Vector2.zero;
        KGUi.Vertical(listaMensajes, 20f, KGUi.Relleno(24), TextAnchor.UpperLeft);
        KGUi.AjustarAlto(listaMensajes);

        scroll = marco.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = visor;
        scroll.content = listaMensajes;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;
        scroll.inertia = true;

        // Preguntas sugeridas
        RectTransform filaSugerencias = KGUi.Nodo("Sugerencias", contenido);
        var hSugerencias = KGUi.Horizontal(filaSugerencias, 16f, null, TextAnchor.MiddleLeft);
        hSugerencias.childForceExpandWidth = true;
        sugerencias = new[]
        {
            KGUi.Boton(filaSugerencias, "SugerenciaEjercicios", "Ejercicios recomendados", KGTheme.Tarjeta,
                KGTheme.TextoPrincipal, () => Enviar(PreguntaEjercicios), KGUi.EstiloBoton.Contorno, 96f, 48f, KGTheme.TamPequeno),
            KGUi.Boton(filaSugerencias, "SugerenciaRiesgo", "¿Por qué este riesgo?", KGTheme.Tarjeta,
                KGTheme.TextoPrincipal, () => Enviar(PreguntaRiesgo), KGUi.EstiloBoton.Contorno, 96f, 48f, KGTheme.TamPequeno)
        };
        foreach (Button b in sugerencias) KGUi.Tamano(b, flexibleAncho: 1);

        // Campo de texto + enviar
        RectTransform filaEntrada = KGUi.Nodo("Entrada", contenido);
        KGUi.Horizontal(filaEntrada, 16f, null, TextAnchor.MiddleLeft);
        campo = KGUi.CampoTexto(filaEntrada, "Pregunta", "Escribe tu pregunta…", 128f, false);
        campo.characterLimit = 400;
        campo.onValueChanged.AddListener(_ => ActualizarBotones());
        campo.onSubmit.AddListener(texto => Enviar(texto));
        botonEnviar = KGUi.Boton(filaEntrada, "Enviar", "Enviar", KGTheme.RiesgoAlto, KGTheme.TextoPrincipal,
            () => Enviar(campo.text), KGUi.EstiloBoton.Relleno, 128f);
        KGUi.Tamano(botonEnviar, ancho: 230f);
    }

    // ------------------------------------------------------------------ abrir / cerrar

    public void Abrir(ApiKneeGuard.Jugador nuevo)
    {
        jugador = nuevo;
        subtitulo.text = "Sobre " + KGTheme.NombreLimpio(nuevo.nombre) + " · " + KGTheme.TextoRiesgo(nuevo.semaforo) +
                         (api != null && api.EnModoDemo ? " · modo demo" : "");

        // La conversación ocupa algo menos de la mitad de la pantalla útil
        float altoUtil = zonaSegura.rect.height;
        altoMensajes.minHeight = altoMensajes.preferredHeight = Mathf.Clamp(altoUtil * 0.42f, 420f, 900f);

        ReconstruirConversacion();
        if (string.IsNullOrEmpty(campo.text)) campo.text = PreguntaEjercicios;
        ActualizarBotones();
        sheet.Reajustar();
        sheet.Abrir();
        BajarAlFinal();
    }

    public void Cerrar() => sheet.Cerrar();

    private void AlCerrarHoja()
    {
        campo.DeactivateInputField();
        ultimoTeclado = -1f;
    }

    // ------------------------------------------------------------------ conversación

    private List<ApiKneeGuard.MensajeChat> Historial(int playerId)
    {
        if (!historiales.TryGetValue(playerId, out List<ApiKneeGuard.MensajeChat> lista))
        {
            lista = new List<ApiKneeGuard.MensajeChat>();
            historiales[playerId] = lista;
        }
        return lista;
    }

    private void ReconstruirConversacion()
    {
        for (int i = listaMensajes.childCount - 1; i >= 0; i--) Destroy(listaMensajes.GetChild(i).gameObject);
        burbujaCargando = null;

        List<ApiKneeGuard.MensajeChat> historial = Historial(jugador.player_id);
        if (historial.Count == 0)
        {
            Burbuja(false, "Hola. Pregúntame cómo reducir el riesgo de lesión de rodilla de " +
                           KGTheme.NombreLimpio(jugador.nombre) + ". Uso sus datos y el resultado del modelo para responder.");
        }
        foreach (ApiKneeGuard.MensajeChat mensaje in historial)
            Burbuja(mensaje.role == "user", mensaje.content);
        if (cargando) MostrarCargando();
    }

    private Image Burbuja(bool delUsuario, string texto, bool esError = false)
    {
        Image tarjeta = KGUi.Tarjeta(listaMensajes, delUsuario ? "MensajeUsuario" : "MensajeIA",
            delUsuario ? KGTheme.TarjetaElevada : KGTheme.Tarjeta,
            esError ? KGTheme.RiesgoAlto : KGTheme.Borde, 32f, esError ? 3f : 2f);
        KGUi.Vertical(tarjeta, 8f, KGUi.Relleno(32, 32, 24, 26));
        KGUi.Texto(tarjeta.transform, "Autor", esError ? "No se ha podido responder" : delUsuario ? "Tú" : "KneeGuard IA",
            KGTheme.TamPequeno - 4f, esError ? KGTheme.RiesgoAlto : KGTheme.TextoSecundario, FontStyles.Bold);
        KGUi.Texto(tarjeta.transform, "Texto", texto, KGTheme.TamCuerpo - 2f, KGTheme.TextoPrincipal);
        return tarjeta;
    }

    private void MostrarCargando()
    {
        Image tarjeta = Burbuja(false, "La IA está pensando");
        burbujaCargando = tarjeta.gameObject;
        textoCargando = tarjeta.transform.Find("Texto").GetComponent<TextMeshProUGUI>();
        textoCargando.color = KGTheme.TextoSecundario;
        if (animacionPuntos != null) StopCoroutine(animacionPuntos);
        animacionPuntos = StartCoroutine(AnimarPuntos());
    }

    private IEnumerator AnimarPuntos()
    {
        int n = 0;
        while (burbujaCargando != null && textoCargando != null)
        {
            textoCargando.text = "La IA está pensando" + new string('.', n % 4);
            n++;
            yield return new WaitForSecondsRealtime(0.4f);
        }
        animacionPuntos = null;
    }

    private void QuitarCargando()
    {
        if (burbujaCargando != null) Destroy(burbujaCargando);
        burbujaCargando = null;
        textoCargando = null;
    }

    // ------------------------------------------------------------------ enviar

    private void Enviar(string pregunta)
    {
        if (cargando || jugador == null) return;
        pregunta = (pregunta ?? "").Trim();
        if (pregunta.Length == 0) return;

        campo.text = "";
        campo.DeactivateInputField();
        Burbuja(true, pregunta);
        Solicitar(pregunta);
    }

    private void Solicitar(string pregunta)
    {
        ApiKneeGuard.Jugador objetivo = jugador;
        List<ApiKneeGuard.MensajeChat> historial = Historial(objetivo.player_id);
        var anteriores = new List<ApiKneeGuard.MensajeChat>(historial);
        int idPeticion = ++peticionActual;

        cargando = true;
        ActualizarBotones();
        MostrarCargando();
        BajarAlFinal();

        api.PedirConsejo(objetivo, anteriores, pregunta, (respuesta, error) =>
        {
            if (idPeticion != peticionActual) return;
            cargando = false;
            if (this == null) return;
            QuitarCargando();

            bool mismoJugador = jugador != null && jugador.player_id == objetivo.player_id;
            if (string.IsNullOrEmpty(error))
            {
                historial.Add(new ApiKneeGuard.MensajeChat { role = "user", content = pregunta });
                historial.Add(new ApiKneeGuard.MensajeChat { role = "assistant", content = respuesta });
                if (mismoJugador) Burbuja(false, respuesta);
            }
            else if (mismoJugador)
            {
                Image tarjeta = Burbuja(false, error, true);
                Button reintentar = KGUi.Boton(tarjeta.transform, "Reintentar", "Reintentar", KGTheme.Tarjeta,
                    KGTheme.TextoPrincipal, null, KGUi.EstiloBoton.Contorno, 96f, 40f, KGTheme.TamPequeno);
                reintentar.onClick.AddListener(() =>
                {
                    if (cargando) return;
                    Destroy(tarjeta.gameObject);
                    Solicitar(pregunta);
                });
            }

            ActualizarBotones();
            if (mismoJugador && sheet.EstaAbierta) BajarAlFinal();
        });
    }

    private void ActualizarBotones()
    {
        botonEnviar.interactable = !cargando && !string.IsNullOrWhiteSpace(campo.text);
        KGUi.TextoBoton(botonEnviar, cargando ? "…" : "Enviar");
        foreach (Button b in sugerencias) b.interactable = !cargando;
    }

    private void BajarAlFinal()
    {
        if (isActiveAndEnabled) StartCoroutine(BajarAlFinalRutina());
    }

    private IEnumerator BajarAlFinalRutina()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(listaMensajes);
        scroll.verticalNormalizedPosition = 0f;
    }

    // ------------------------------------------------------------------ teclado del móvil

    private void Update()
    {
        if (!sheet.EstaAbierta || canvas == null) return;
        float alto = 0f;
        if (campo.isFocused && TouchScreenKeyboard.isSupported && TouchScreenKeyboard.visible)
            alto = TouchScreenKeyboard.area.height / Mathf.Max(0.01f, canvas.rootCanvas.scaleFactor);
        if (Mathf.Abs(alto - ultimoTeclado) < 1f) return;
        ultimoTeclado = alto;
        sheet.DesplazarPorTeclado(alto);
    }
}
