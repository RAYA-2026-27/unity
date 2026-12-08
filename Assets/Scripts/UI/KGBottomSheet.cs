using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Hoja inferior ("bottom sheet") reutilizable: velo oscuro + tarjeta que sube desde abajo con animación.
// Tocar el velo o pulsar el botón Atrás de Android la cierra.
public class KGBottomSheet : MonoBehaviour
{
    private static readonly List<KGBottomSheet> Abiertas = new List<KGBottomSheet>();

    public RectTransform Contenido { get; private set; }
    public bool EstaAbierta { get; private set; }
    public event Action AlCerrar;

    private RectTransform hoja;
    private CanvasGroup grupoVelo;
    private CanvasGroup grupoHoja;
    private Coroutine animacion;
    private float alturaExtra;
    private const float Duracion = 0.28f;

    // Crea la hoja dentro de 'padre' (normalmente la zona segura). Empieza oculta.
    public static KGBottomSheet Crear(Transform padre, string nombre)
    {
        RectTransform raiz = KGUi.Nodo(nombre, padre);
        KGUi.Estirar(raiz);
        KGBottomSheet sheet = raiz.gameObject.AddComponent<KGBottomSheet>();
        sheet.Construir();
        raiz.gameObject.SetActive(false);
        return sheet;
    }

    private void Construir()
    {
        // Velo: oscurece la pantalla y cierra la hoja al tocarlo
        Image velo = KGUi.Imagen(transform, "Velo", KGTheme.Velo);
        KGUi.Estirar(velo.rectTransform, 0, 0, -400, -400);   // cubre también la zona fuera del área segura
        velo.raycastTarget = true;
        Button botonVelo = velo.gameObject.AddComponent<Button>();
        botonVelo.transition = Selectable.Transition.None;
        botonVelo.navigation = new Navigation { mode = Navigation.Mode.None };
        botonVelo.onClick.AddListener(Cerrar);
        grupoVelo = velo.gameObject.AddComponent<CanvasGroup>();
        grupoVelo.alpha = 0f;

        // Hoja: esquinas redondeadas arriba; las de abajo quedan por debajo del borde de la pantalla
        alturaExtra = KGTheme.RadioTarjeta + 8f;
        Image fondo = KGUi.Tarjeta(transform, "Hoja", KGTheme.Tarjeta, KGTheme.Borde, 56f, 2f);
        fondo.raycastTarget = true;   // bloquea los toques para que no lleguen al velo
        hoja = fondo.rectTransform;
        hoja.anchorMin = new Vector2(0f, 0f);
        hoja.anchorMax = new Vector2(1f, 0f);
        hoja.pivot = new Vector2(0.5f, 0f);
        hoja.offsetMin = new Vector2(-2f, 0f);
        hoja.offsetMax = new Vector2(2f, 0f);
        grupoHoja = fondo.gameObject.AddComponent<CanvasGroup>();

        KGUi.Vertical(fondo, KGTheme.Espacio,
            KGUi.Relleno(KGTheme.Margen, KGTheme.Margen, 28f, KGTheme.Margen + alturaExtra), TextAnchor.UpperCenter);
        KGUi.AjustarAlto(fondo);
        KGUi.Asa(hoja);
        Contenido = hoja;
    }

    public void Abrir()
    {
        if (EstaAbierta) return;
        EstaAbierta = true;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        Abiertas.Remove(this);
        Abiertas.Add(this);
        grupoHoja.interactable = true;
        grupoHoja.blocksRaycasts = true;
        grupoVelo.blocksRaycasts = true;
        Animar(true);
    }

    public void Cerrar()
    {
        if (!EstaAbierta) return;
        EstaAbierta = false;
        Abiertas.Remove(this);
        grupoHoja.interactable = false;
        grupoVelo.blocksRaycasts = false;
        Animar(false);
        AlCerrar?.Invoke();
    }

    // Recalcula la altura tras cambiar el contenido (por ejemplo, al llegar una respuesta).
    public void Reajustar()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(hoja);
    }

    // Cierra la hoja que está encima de todas (botón Atrás de Android). Devuelve true si cerró alguna.
    public static bool CerrarLaDeArriba()
    {
        if (Abiertas.Count == 0) return false;
        Abiertas[Abiertas.Count - 1].Cerrar();
        return true;
    }

    private void Animar(bool abrir)
    {
        if (animacion != null) StopCoroutine(animacion);
        animacion = StartCoroutine(Animacion(abrir));
    }

    private IEnumerator Animacion(bool abrir)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(hoja);
        float alto = Mathf.Max(hoja.rect.height, 200f);
        float abajo = -alto - 40f;
        float arriba = -alturaExtra;
        float inicioY = abrir ? (hoja.anchoredPosition.y > abajo + 1f && hoja.anchoredPosition.y < arriba ? hoja.anchoredPosition.y : abajo) : hoja.anchoredPosition.y;
        float finY = abrir ? arriba : abajo;
        float inicioVelo = grupoVelo.alpha;
        float finVelo = abrir ? 1f : 0f;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Duracion;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);   // ease-out cúbico
            hoja.anchoredPosition = new Vector2(0f, Mathf.Lerp(inicioY, finY, k));
            grupoVelo.alpha = Mathf.Lerp(inicioVelo, finVelo, k);
            yield return null;
        }

        hoja.anchoredPosition = new Vector2(0f, finY);
        grupoVelo.alpha = finVelo;
        animacion = null;
        if (!abrir) gameObject.SetActive(false);
    }

    // Desplaza la hoja hacia arriba cuando aparece el teclado del móvil.
    public void DesplazarPorTeclado(float altoTeclado)
    {
        if (!EstaAbierta || animacion != null) return;
        hoja.anchoredPosition = new Vector2(0f, -alturaExtra + altoTeclado);
    }

    private void OnDisable()
    {
        Abiertas.Remove(this);
    }
}
