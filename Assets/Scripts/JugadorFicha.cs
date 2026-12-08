using UnityEngine;
using UnityEngine.EventSystems;

// Componente de cada ficha. El Collider del cilindro permite hacer clic con el ratón
// en el Editor y tocar la ficha en un dispositivo compatible.
public class JugadorFicha : MonoBehaviour, IPointerClickHandler
{
    public ApiKneeGuard.Jugador datos;
    private PanelJugador panel;
    private Vector3 escalaNormal;
    private Renderer render;

    public void Configurar(ApiKneeGuard.Jugador jugador, PanelJugador panelJugador)
    {
        datos = jugador;
        panel = panelJugador;
        escalaNormal = transform.localScale;
        render = GetComponent<Renderer>();
    }

    private void OnMouseDown()
    {
        Seleccionar();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        Seleccionar();
    }

    private void Seleccionar()
    {
        transform.localScale = escalaNormal * 1.18f;
        if (panel != null) panel.Mostrar(datos);
    }
}
