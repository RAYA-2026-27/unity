using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Pequeña animación de escala al pulsar un botón, como el efecto "tap" de las apps nativas.
// Usa los eventos del EventSystem (Input System), no OnMouseDown, así que funciona igual con el ratón y con el dedo.
public class KGPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public float escalaPulsado = 0.96f;
    public float velocidad = 18f;

    private Selectable selectable;
    private Vector3 escalaBase = Vector3.one;
    private float objetivo = 1f;
    private float actual = 1f;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
        escalaBase = transform.localScale;
    }

    private void OnDisable()
    {
        objetivo = actual = 1f;
        transform.localScale = escalaBase;
    }

    public void OnPointerDown(PointerEventData datos)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        objetivo = escalaPulsado;
    }

    public void OnPointerUp(PointerEventData datos) => objetivo = 1f;

    public void OnPointerExit(PointerEventData datos) => objetivo = 1f;

    private void Update()
    {
        if (Mathf.Approximately(actual, objetivo)) return;
        actual = Mathf.MoveTowards(actual, objetivo, velocidad * Time.unscaledDeltaTime * (1f - escalaPulsado) * 4f);
        transform.localScale = escalaBase * actual;
    }
}
