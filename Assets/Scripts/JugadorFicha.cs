using UnityEngine;

// Componente de cada ficha. El Collider del cilindro permite hacer clic con el ratón
// en el Editor y tocar la ficha en un dispositivo compatible.
public class JugadorFicha : MonoBehaviour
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
        transform.localScale = escalaNormal * 1.18f;
        if (panel != null) panel.Mostrar(datos);
    }
}
