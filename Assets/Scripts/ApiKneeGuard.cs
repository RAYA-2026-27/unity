using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Cliente de la API de KneeGuard (servidor FastAPI, carpeta xat_ia/api.py).
//   GET  /players?semaforo=ALTO|MEDIO|BAJO&limit=N  -> jugadores con su riesgo
//   POST /chat  {missatges, player_id, question}    -> {"resposta": "..."}
// Si el servidor no responde, la app pasa sola a modo demo con Resources/jugadores_demo.json.
public class ApiKneeGuard : MonoBehaviour
{
    [Header("Servidor")]
    [Tooltip("Dirección del servidor FastAPI. En el móvil hay que poner la IP del portátil (se puede cambiar desde la app).")]
    public string urlBase = "http://127.0.0.1:8000";
    [Tooltip("Ignora el servidor y usa siempre los jugadores de ejemplo.")]
    public bool forzarModoDemo = false;
    [Tooltip("Jugadores que se piden de cada nivel de riesgo para montar el once.")]
    public int jugadoresPorNivel = 40;
    public int timeoutListaSegundos = 8;
    public int timeoutChatSegundos = 150;

    private const string ClaveUrl = "kneeguard_url_servidor";
    private const string ClaveDemo = "kneeguard_forzar_demo";
    private static readonly string[] Niveles = { "ALTO", "MEDIO", "BAJO" };

    public bool EnModoDemo { get; private set; } = true;

    public string UrlServidor => PlayerPrefs.GetString(ClaveUrl, urlBase);
    public bool DemoForzadaPorUsuario => PlayerPrefs.GetInt(ClaveDemo, forzarModoDemo ? 1 : 0) == 1;

    // ------------------------------------------------------------------ modelos de datos

    // Los números llegan como float porque el CSV del modelo los guarda con decimales (2.0).
    [Serializable]
    public class Jugador
    {
        public int player_id;
        public string nombre;
        public string main_position;
        public float age;
        public double valor_mercado;
        public int decil;
        public string semaforo;
        public int de_cada_100;
        public float score;
        public float hist_n_inj;
        public float hist_n_knee;
        public float hist_n_acl;
        public float last2_n_inj;
    }

    [Serializable]
    public class MensajeChat
    {
        public string role;
        public string content;
    }

    [Serializable] private class ListaJugadores { public List<Jugador> jugadores; }

    [Serializable]
    private class PeticionChat
    {
        public List<MensajeChat> missatges;
        public int player_id;
        public string question;
    }

    [Serializable] private class RespuestaChat { public string resposta; }
    [Serializable] private class RespuestaError { public string detail; }

    // ------------------------------------------------------------------ configuración

    public void GuardarServidor(string direccion, bool usarDemo)
    {
        string url = NormalizarUrl(direccion);
        if (!string.IsNullOrEmpty(url)) PlayerPrefs.SetString(ClaveUrl, url);
        PlayerPrefs.SetInt(ClaveDemo, usarDemo ? 1 : 0);
        PlayerPrefs.Save();
    }

    // "192.168.1.35" -> "http://192.168.1.35:8000"
    public static string NormalizarUrl(string direccion)
    {
        if (string.IsNullOrWhiteSpace(direccion)) return null;
        string url = direccion.Trim().TrimEnd('/');
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            url = "http://" + url;
        string sinEsquema = url.Substring(url.IndexOf("://", StringComparison.Ordinal) + 3);
        if (!sinEsquema.Contains(":")) url += ":8000";
        return url;
    }

    // ------------------------------------------------------------------ jugadores

    // Devuelve la lista de jugadores, si viene del servidor y, si ha fallado, el motivo.
    public void CargarJugadores(Action<List<Jugador>, bool, string> terminado)
    {
        StartCoroutine(CargarJugadoresRutina(terminado));
    }

    private IEnumerator CargarJugadoresRutina(Action<List<Jugador>, bool, string> terminado)
    {
        if (DemoForzadaPorUsuario)
        {
            EnModoDemo = true;
            terminado(CargarDemo(), false, null);
            yield break;
        }

        var todos = new List<Jugador>();
        foreach (string nivel in Niveles)
        {
            string url = UrlServidor + "/players?semaforo=" + nivel + "&limit=" + Mathf.Max(1, jugadoresPorNivel);
            using (UnityWebRequest peticion = UnityWebRequest.Get(url))
            {
                peticion.timeout = Mathf.Max(1, timeoutListaSegundos);
                yield return peticion.SendWebRequest();

                List<Jugador> lista = null;
                if (peticion.result == UnityWebRequest.Result.Success)
                    lista = LeerLista(peticion.downloadHandler.text);

                if (lista == null)
                {
                    EnModoDemo = true;
                    terminado(CargarDemo(), false, MensajeAmigable(peticion));
                    yield break;
                }
                todos.AddRange(lista);
            }
        }

        EnModoDemo = false;
        terminado(todos, true, null);
    }

    private static List<Jugador> LeerLista(string json)
    {
        try
        {
            // JsonUtility no acepta un array en la raíz: lo envolvemos en un objeto.
            ListaJugadores lista = JsonUtility.FromJson<ListaJugadores>("{\"jugadores\":" + json + "}");
            return lista != null && lista.jugadores != null ? lista.jugadores : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning("KneeGuard: respuesta de /players no válida. " + e.Message);
            return null;
        }
    }

    public List<Jugador> CargarDemo()
    {
        TextAsset archivo = Resources.Load<TextAsset>("jugadores_demo");
        if (archivo == null)
        {
            Debug.LogError("KneeGuard: falta Assets/Resources/jugadores_demo.json");
            return new List<Jugador>();
        }
        ListaJugadores lista = JsonUtility.FromJson<ListaJugadores>(archivo.text);
        return lista != null && lista.jugadores != null ? lista.jugadores : new List<Jugador>();
    }

    // ------------------------------------------------------------------ chat

    // historial: mensajes anteriores de la conversación (sin la pregunta nueva).
    public void PedirConsejo(Jugador jugador, List<MensajeChat> historial, string pregunta, Action<string, string> terminado)
    {
        StartCoroutine(PedirConsejoRutina(jugador, historial, pregunta, terminado));
    }

    private IEnumerator PedirConsejoRutina(Jugador jugador, List<MensajeChat> historial, string pregunta, Action<string, string> terminado)
    {
        if (EnModoDemo)
        {
            yield return new WaitForSecondsRealtime(1.1f);
            terminado(RespuestaDemo(jugador), null);
            yield break;
        }

        var mensajes = new List<MensajeChat>();
        if (historial != null) mensajes.AddRange(historial);
        mensajes.Add(new MensajeChat { role = "user", content = pregunta });

        string json = JsonUtility.ToJson(new PeticionChat
        {
            missatges = mensajes,
            player_id = jugador.player_id,
            question = pregunta
        });

        using (var peticion = new UnityWebRequest(UrlServidor + "/chat", UnityWebRequest.kHttpVerbPOST))
        {
            peticion.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            peticion.downloadHandler = new DownloadHandlerBuffer();
            peticion.SetRequestHeader("Content-Type", "application/json");
            peticion.timeout = Mathf.Max(1, timeoutChatSegundos);
            yield return peticion.SendWebRequest();

            if (peticion.result != UnityWebRequest.Result.Success)
            {
                terminado(null, MensajeAmigable(peticion));
                yield break;
            }

            string respuesta = null;
            try { respuesta = JsonUtility.FromJson<RespuestaChat>(peticion.downloadHandler.text)?.resposta; }
            catch (Exception e) { Debug.LogWarning("KneeGuard: respuesta de /chat no válida. " + e.Message); }

            if (string.IsNullOrWhiteSpace(respuesta))
                terminado(null, "La IA no ha devuelto ninguna respuesta. Prueba otra vez.");
            else
                terminado(respuesta.Trim(), null);
        }
    }

    // Respuesta de ejemplo cuando no hay servidor (modo demo).
    public static string RespuestaDemo(Jugador jugador)
    {
        string nombre = KGTheme.NombreLimpio(jugador.nombre);
        string nivel = KGTheme.TextoRiesgo(jugador.semaforo).ToLowerInvariant();
        var texto = new StringBuilder();
        texto.Append("Respuesta de ejemplo (modo demo, sin conexión con el servidor).\n\n");
        texto.Append(nombre).Append(" tiene ").Append(nivel).Append(": de cada 100 jugadores con un perfil parecido, ")
            .Append(jugador.de_cada_100).Append(" se lesionan la rodilla en una temporada. Un plan preventivo razonable:\n\n");
        texto.Append("• Calentamiento FIFA 11+ antes de cada sesión (unos 20 minutos).\n");
        texto.Append("• Fuerza excéntrica de isquiotibiales (curl nórdico, 3 × 6) dos días por semana.\n");
        texto.Append("• Equilibrio a una pierna y propiocepción (3 × 30 s por pierna).\n");
        texto.Append("• Técnica de aterrizaje y de cambios de dirección.\n");
        if (jugador.hist_n_knee > 0)
            texto.Append("• Seguimiento con el fisioterapeuta por su lesión de rodilla previa.\n");
        if (jugador.semaforo == "ALTO")
            texto.Append("• Controlar la carga de partidos y entrenamientos durante las próximas semanas.\n");
        texto.Append("\nEsta orientación no sustituye una valoración médica.");
        return texto.ToString();
    }

    // ------------------------------------------------------------------ errores

    private static string MensajeAmigable(UnityWebRequest peticion)
    {
        string error = peticion.error ?? "";
        if (peticion.result == UnityWebRequest.Result.ConnectionError)
        {
            if (error.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0 ||
                error.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0)
                return "El servidor está tardando demasiado en responder. Inténtalo de nuevo en unos segundos.";
            return "No se ha podido conectar con el servidor. Comprueba que está encendido y que el móvil está en la misma red Wi-Fi.";
        }

        long codigo = peticion.responseCode;
        if (codigo == 404) return "Este jugador no está en el servidor. Recarga la plantilla.";
        if (codigo == 502)
        {
            string detalle = LeerDetalle(peticion);
            return string.IsNullOrEmpty(detalle)
                ? "El asistente de IA no está disponible. Comprueba que Ollama está abierto."
                : detalle;
        }
        if (codigo == 400 || codigo == 422) return "El servidor no ha entendido la petición. Revisa que la app y el servidor estén actualizados.";
        return "Algo ha fallado al hablar con el servidor (código " + codigo + "). Inténtalo de nuevo.";
    }

    private static string LeerDetalle(UnityWebRequest peticion)
    {
        try { return JsonUtility.FromJson<RespuestaError>(peticion.downloadHandler?.text ?? "")?.detail; }
        catch { return null; }
    }
}
