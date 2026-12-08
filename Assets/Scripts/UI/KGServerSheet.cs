using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Ajustes del servidor: en el móvil hay que escribir la IP del portátil donde corre FastAPI.
public class KGServerSheet : MonoBehaviour
{
    public event Action AlCambiarServidor;

    private ApiKneeGuard api;
    private KGBottomSheet sheet;
    private TMP_InputField campo;
    private TextMeshProUGUI estado;

    public static KGServerSheet Crear(Transform padre, ApiKneeGuard api)
    {
        KGBottomSheet sheet = KGBottomSheet.Crear(padre, "AjustesServidor");
        KGServerSheet ajustes = sheet.gameObject.AddComponent<KGServerSheet>();
        ajustes.api = api;
        ajustes.sheet = sheet;
        ajustes.Construir(sheet.Contenido);
        sheet.AlCerrar += () => ajustes.campo.DeactivateInputField();
        return ajustes;
    }

    private void Construir(RectTransform contenido)
    {
        KGUi.Texto(contenido, "Titulo", "Servidor de KneeGuard", 52f, KGTheme.TextoPrincipal, FontStyles.Bold);
        estado = KGUi.Texto(contenido, "Estado", "", KGTheme.TamPequeno, KGTheme.TextoSecundario);
        KGUi.Texto(contenido, "Ayuda",
            "Escribe la IP del portátil donde está el servidor FastAPI. Arráncalo con --host 0.0.0.0 y conecta el móvil a la misma red Wi-Fi. Ejemplo: 192.168.1.35",
            KGTheme.TamCuerpo - 4f, KGTheme.TextoSecundario);

        campo = KGUi.CampoTexto(contenido, "Direccion", "IP o dirección del servidor", 128f, false);
        campo.contentType = TMP_InputField.ContentType.Standard;
        campo.keyboardType = TouchScreenKeyboardType.URL;
        campo.onSubmit.AddListener(_ => Conectar());

        KGUi.Boton(contenido, "Conectar", "Conectar", KGTheme.TextoPrincipal, KGTheme.Fondo, Conectar);
        KGUi.Boton(contenido, "UsarDemo", "Usar jugadores de ejemplo", KGTheme.Tarjeta, KGTheme.TextoPrincipal,
            UsarDemo, KGUi.EstiloBoton.Contorno, KGTheme.AltoBotonSecundario);
        KGUi.Boton(contenido, "Cerrar", "Cerrar", KGTheme.Tarjeta, KGTheme.TextoSecundario,
            () => sheet.Cerrar(), KGUi.EstiloBoton.Texto, KGTheme.AltoBotonSecundario);
    }

    public void Abrir()
    {
        campo.text = api.UrlServidor;
        estado.text = api.DemoForzadaPorUsuario
            ? "Ahora mismo: jugadores de ejemplo (elegido por ti)."
            : api.EnModoDemo
                ? "Ahora mismo: modo demo, porque no se ha podido conectar con " + api.UrlServidor + "."
                : "Ahora mismo: conectado a " + api.UrlServidor + ".";
        sheet.Reajustar();
        sheet.Abrir();
    }

    private void Conectar()
    {
        if (string.IsNullOrWhiteSpace(campo.text)) return;
        api.GuardarServidor(campo.text, false);
        sheet.Cerrar();
        AlCambiarServidor?.Invoke();
    }

    private void UsarDemo()
    {
        api.GuardarServidor(campo.text, true);
        sheet.Cerrar();
        AlCambiarServidor?.Invoke();
    }
}
