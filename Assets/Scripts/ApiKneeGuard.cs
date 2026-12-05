using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Cliente de la API de KneeGuard. También puede trabajar sin servidor leyendo
// Resources/jugadores_demo.json, para que la escena se pueda probar desde el Editor.
public class ApiKneeGuard : MonoBehaviour
{
    [Header("Fuente de datos")]
    public bool modoDemo = true;
    public string urlBase = "http://127.0.0.1:8000";
    public int limiteJugadores = 60;
    public int timeoutSegundos = 150;

    [Header("Chat")]
    public bool usarEndpointChat = true;

    [Serializable]
    public class Jugador
    {
        public int player_id;
        public string nombre;
        public string main_position;
        public float age;
        public long valor_mercado;
        public int decil;
        public string semaforo;
        public int de_cada_100;
        public float score;
        public int hist_n_knee;
        public int last2_n_inj;
    }

    [Serializable]
    private class ListaJugadores { public List<Jugador> jugadores; }

    [Serializable]
    private class PeticionChat
    {
        public int player_id;
        public string question;
    }

    [Serializable]
    private class PeticionXat { public List<Mensaje> missatges; }

    [Serializable]
    private class Mensaje
    {
        public string role;
        public string content;
    }

    [Serializable]
    private class RespuestaChat { public string answer; }

    [Serializable]
    private class RespuestaXat { public string resposta; }

    [Serializable]
    private class RespuestaError { public string detail; }

    public void ObtenerJugadores(Action<List<Jugador>, string> terminado)
    {
        StartCoroutine(ObtenerJugadoresRutina(terminado));
    }

    private IEnumerator ObtenerJugadoresRutina(Action<List<Jugador>, string> terminado)
    {
        if (modoDemo)
        {
            TextAsset archivo = Resources.Load<TextAsset>("jugadores_demo");
            if (archivo == null)
            {
                terminado(null, "No se encuentra Resources/jugadores_demo.json.");
                yield break;
            }

            ListaJugadores listaDemo = JsonUtility.FromJson<ListaJugadores>(archivo.text);
            terminado(listaDemo != null && listaDemo.jugadores != null
                ? listaDemo.jugadores : new List<Jugador>(), null);
            yield break;
        }

        string url = urlBase.TrimEnd('/') + "/players?limit=" + limiteJugadores;
        using (UnityWebRequest peticion = UnityWebRequest.Get(url))
        {
            peticion.timeout = timeoutSegundos;
            yield return peticion.SendWebRequest();

            if (peticion.result != UnityWebRequest.Result.Success)
            {
                terminado(null, MensajeError(peticion));
                yield break;
            }

            // JsonUtility no acepta un array en la raíz.
            ListaJugadores lista = JsonUtility.FromJson<ListaJugadores>(
                "{\"jugadores\":" + peticion.downloadHandler.text + "}");
            terminado(lista != null && lista.jugadores != null
                ? lista.jugadores : new List<Jugador>(), null);
        }
    }

    public void PedirConsejo(Jugador jugador, string pregunta, Action<string, string> terminado)
    {
        StartCoroutine(PedirConsejoRutina(jugador, pregunta, terminado));
    }

    private IEnumerator PedirConsejoRutina(Jugador jugador, string pregunta, Action<string, string> terminado)
    {
        if (modoDemo)
        {
            yield return new WaitForSeconds(0.45f);
            terminado("Para este jugador se recomienda un programa progresivo de fuerza de " +
                "cuádriceps y glúteo, trabajo de equilibrio y calentamiento dinámico. " +
                "La carga debe adaptarse con un profesional sanitario. Esta orientación " +
                "no sustituye una valoración médica.", null);
            yield break;
        }

        string url = urlBase.TrimEnd('/') + (usarEndpointChat ? "/chat" : "/xat");
        string json;

        if (usarEndpointChat)
        {
            json = JsonUtility.ToJson(new PeticionChat
            {
                player_id = jugador.player_id,
                question = pregunta
            });
        }
        else
        {
            string contexto = "Jugador: " + jugador.nombre + ", posición: " + jugador.main_position +
                ", edad: " + jugador.age.ToString("F1") + ", riesgo: " + jugador.semaforo +
                " (" + jugador.de_cada_100 + " de cada 100), lesiones de rodilla previas: " +
                jugador.hist_n_knee + ". " + pregunta;
            json = JsonUtility.ToJson(new PeticionXat
            {
                missatges = new List<Mensaje> { new Mensaje { role = "user", content = contexto } }
            });
        }

        using (UnityWebRequest peticion = new UnityWebRequest(url, "POST"))
        {
            peticion.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            peticion.downloadHandler = new DownloadHandlerBuffer();
            peticion.SetRequestHeader("Content-Type", "application/json");
            peticion.timeout = timeoutSegundos;
            yield return peticion.SendWebRequest();

            if (peticion.result != UnityWebRequest.Result.Success)
            {
                terminado(null, MensajeError(peticion));
                yield break;
            }

            string respuesta = usarEndpointChat
                ? JsonUtility.FromJson<RespuestaChat>(peticion.downloadHandler.text).answer
                : JsonUtility.FromJson<RespuestaXat>(peticion.downloadHandler.text).resposta;
            terminado(respuesta, null);
        }
    }

    private string MensajeError(UnityWebRequest peticion)
    {
        if (peticion.responseCode == 400 || peticion.responseCode == 422 || peticion.responseCode == 502)
        {
            RespuestaError error = JsonUtility.FromJson<RespuestaError>(peticion.downloadHandler.text);
            if (error != null && !string.IsNullOrEmpty(error.detail)) return error.detail;
        }
        return string.IsNullOrEmpty(peticion.error)
            ? "La API ha respondido con el código " + peticion.responseCode + "."
            : peticion.error;
    }
}
