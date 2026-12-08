using UnityEngine;

// Ajusta un RectTransform a la zona segura de la pantalla (notch, barra de estado y barra de navegación).
// Se recalcula si cambia la zona segura o la resolución.
[RequireComponent(typeof(RectTransform))]
public class KGSafeArea : MonoBehaviour
{
    private RectTransform rect;
    private Rect ultimaZona;
    private Vector2Int ultimaPantalla;

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
        Aplicar();
    }

    private void Update()
    {
        if (Screen.safeArea != ultimaZona || Screen.width != ultimaPantalla.x || Screen.height != ultimaPantalla.y)
            Aplicar();
    }

    private void Aplicar()
    {
        ultimaZona = Screen.safeArea;
        ultimaPantalla = new Vector2Int(Screen.width, Screen.height);
        if (Screen.width <= 0 || Screen.height <= 0) return;

        Vector2 min = ultimaZona.position;
        Vector2 max = ultimaZona.position + ultimaZona.size;
        min.x /= Screen.width;
        min.y /= Screen.height;
        max.x /= Screen.width;
        max.y /= Screen.height;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
