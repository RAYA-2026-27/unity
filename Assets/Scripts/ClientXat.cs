using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// Client de Unity per al backend FastAPI (api.py).
// Fa el mateix que app.py de Streamlit: envia tot l'historial a /xat
// i mostra la resposta del model amb el temps que ha trigat.
public class ClientXat : MonoBehaviour
{
    [Header("Connexió amb FastAPI")]
    public string urlApi = "http://127.0.0.1:8000/xat";
    public int timeoutSegons = 150; // igual que el timeout de app.py

    [Header("Elements de la UI")]
    public TMP_InputField campMissatge;
    public Button botoEnviar;
    public Button botoNovaConversa;
    public TMP_Text textXat;      // on es mostra tota la conversa
    public TMP_Text textEstat;    // spinner / errors / temps
    public ScrollRect scrollXat;  // opcional, per baixar al final

    // ---------- Estructures JSON (han de coincidir amb api.py) ----------

    // Missatge(BaseModel): role + content
    [Serializable]
    public class Missatge
    {
        public string role;
        public string content;
    }

    // EntradaXat(BaseModel): {"missatges": [...]}
    [Serializable]
    public class EntradaXat
    {
        public List<Missatge> missatges;
    }

    // Resposta correcta: {"resposta": "..."}
    [Serializable]
    public class RespostaXat
    {
        public string resposta;
    }

    // Errors 400 i 502: {"detail": "..."}
    [Serializable]
    public class RespostaError
    {
        public string detail;
    }

    // Historial de la conversa (equivalent a st.session_state["historial_ia"]).
    // Guardem el temps a part perquè a FastAPI només li enviem role i content.
    private List<Missatge> historial = new List<Missatge>();
    private List<string> tempsRespostes = new List<string>();

    private bool esperantResposta = false;

    void Start()
    {
        // Els botons es connecten des de l'Inspector (Button → OnClick()):
        //   BotoEnviar        → ClientXat → Enviar()
        //   BotoNovaConversa  → ClientXat → NovaConversa()

        // Enviar també amb la tecla Enter.
        campMissatge.onSubmit.AddListener(_ => Enviar());

        textEstat.text = "Escriu un missatge per consultar el model local.";
        MostrarHistorial();
    }

    // Botó "Nova conversa": elimina l'historial.
    public void NovaConversa()
    {
        if (esperantResposta) return;

        historial.Clear();
        tempsRespostes.Clear();
        textEstat.text = "Conversa nova.";
        MostrarHistorial();
    }

    public void Enviar()
    {
        if (esperantResposta) return;

        string text = campMissatge.text;

        // Igual que a app.py: no enviem missatges buits o només amb espais.
        if (string.IsNullOrWhiteSpace(text))
        {
            textEstat.text = "<color=orange>Escriu un missatge amb contingut.</color>";
            return;
        }

        campMissatge.text = "";
        StartCoroutine(EnviarConversa(text));
    }

    private IEnumerator EnviarConversa(string text)
    {
        esperantResposta = true;
        botoEnviar.interactable = false;

        Missatge nouMissatge = new Missatge { role = "user", content = text };

        // Preparem una llista nova amb l'historial i la pregunta.
        // Encara no modifiquem l'historial guardat.
        List<Missatge> conversa = new List<Missatge>(historial) { nouMissatge };

        // Mostrem la pregunta mentre esperem la resposta.
        MostrarHistorial(nouMissatge);
        textEstat.text = "El model està generant la resposta...";

        string json = JsonUtility.ToJson(new EntradaXat { missatges = conversa });

        using (UnityWebRequest peticio = new UnityWebRequest(urlApi, "POST"))
        {
            peticio.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            peticio.downloadHandler = new DownloadHandlerBuffer();
            peticio.SetRequestHeader("Content-Type", "application/json");
            peticio.timeout = timeoutSegons;

            float t0 = Time.realtimeSinceStartup; // instant abans d'enviar
            yield return peticio.SendWebRequest();
            float t1 = Time.realtimeSinceStartup; // instant en què arriba la resposta
            float temps = t1 - t0;

            long codi = peticio.responseCode;

            if (peticio.result == UnityWebRequest.Result.ConnectionError)
            {
                // Sense resposta del servidor: timeout o FastAPI aturat.
                if (peticio.error != null && peticio.error.ToLower().Contains("timeout"))
                    MostrarError("S'ha superat el temps d'espera de la consulta.");
                else
                    MostrarError("No s'ha pogut connectar amb FastAPI. " +
                                 "Comprova que el backend estigui en funcionament.");
                MostrarHistorial();
            }
            else if (codi == 400 || codi == 502)
            {
                // Aquests errors del backend inclouen un missatge de text a "detail".
                RespostaError error = JsonUtility.FromJson<RespostaError>(peticio.downloadHandler.text);
                MostrarError(error != null && !string.IsNullOrEmpty(error.detail)
                    ? error.detail
                    : "Error del backend (" + codi + ").");
                MostrarHistorial();
            }
            else if (codi == 422)
            {
                MostrarError("La conversa enviada no té el format esperat.");
                MostrarHistorial();
            }
            else if (peticio.result != UnityWebRequest.Result.Success)
            {
                MostrarError("S'ha produït un error en la consulta.");
                MostrarHistorial();
            }
            else
            {
                RespostaXat dades = JsonUtility.FromJson<RespostaXat>(peticio.downloadHandler.text);

                Missatge missatgeAssistent = new Missatge
                {
                    role = "assistant",
                    content = dades.resposta
                };

                // Guardem la pregunta i la resposta només
                // quan la consulta ha acabat correctament.
                historial = conversa;
                historial.Add(missatgeAssistent);

                // Una entrada de temps per cada missatge (buida per als de l'usuari).
                tempsRespostes.Add("");
                tempsRespostes.Add(temps.ToString("F2"));

                textEstat.text = "Temps de resposta: " + temps.ToString("F2") + " s";
                MostrarHistorial();
            }
        }

        esperantResposta = false;
        botoEnviar.interactable = true;
        campMissatge.ActivateInputField();
    }

    // Torna a pintar tota la conversa (com el bucle "for missatge in historial" de app.py).
    // Si hi ha un missatge pendent (la pregunta que encara no té resposta), també el mostra.
    private void MostrarHistorial(Missatge pendent = null)
    {
        StringBuilder sb = new StringBuilder();

        for (int i = 0; i < historial.Count; i++)
        {
            AfegirMissatge(sb, historial[i]);
            if (historial[i].role == "assistant" && !string.IsNullOrEmpty(tempsRespostes[i]))
                sb.AppendLine("<size=80%><color=#888888>Temps de resposta: " +
                              tempsRespostes[i] + " s</color></size>");
            sb.AppendLine();
        }

        if (pendent != null)
            AfegirMissatge(sb, pendent);

        textXat.text = sb.ToString();
        StartCoroutine(BaixarAlFinal());
    }

    private void AfegirMissatge(StringBuilder sb, Missatge m)
    {
        string qui = m.role == "user" ? "<b><color=#4A90E2>Tu:</color></b>" : "<b><color=#50C878>IA:</color></b>";
        sb.AppendLine(qui + " " + m.content);
    }

    private void MostrarError(string missatge)
    {
        textEstat.text = "<color=red>" + missatge + "</color>";
    }

    private IEnumerator BaixarAlFinal()
    {
        if (scrollXat == null) yield break;
        yield return null; // esperem un frame perquè el text s'actualitzi
        Canvas.ForceUpdateCanvases();
        scrollXat.verticalNormalizedPosition = 0f;
    }
}
