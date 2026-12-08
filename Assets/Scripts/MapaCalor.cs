using UnityEngine;

// Disco semitransparente que indica la zona habitual de juego coloreada por el riesgo.
// No representa el lugar donde ocurrirá una lesión.
public class MapaCalor : MonoBehaviour
{
    public void Configurar(Color color, float intensidad)
    {
        Renderer render = GetComponent<Renderer>();
        if (render == null) return;

        Shader shader = Shader.Find("UI/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader);
        render.sharedMaterial = material;
        Color colorTransparente = new Color(color.r, color.g, color.b, Mathf.Clamp(intensidad, 0.18f, 0.65f));
        material.color = colorTransparente;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", colorTransparente);
        material.SetFloat("_Surface", 1f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.renderQueue = 3000;
    }
}
