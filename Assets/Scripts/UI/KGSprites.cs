using UnityEngine;

// Sprites generados por código (círculo, anillo y rectángulo redondeado).
// Así la interfaz no depende de imágenes externas ni de shaders especiales:
// todo se dibuja con el material UI por defecto, que funciona en cualquier móvil.
public static class KGSprites
{
    private const int TamRedondeado = 128;
    private const int RadioRedondeado = 48;   // en píxeles de la textura

    private static Sprite circulo;
    private static Sprite redondeado;
    private static Sprite anillo;

    public static Sprite Circulo => circulo != null ? circulo : (circulo = CrearCirculo(256));
    public static Sprite Redondeado => redondeado != null ? redondeado : (redondeado = CrearRedondeado());
    public static Sprite Anillo => anillo != null ? anillo : (anillo = CrearAnillo(512, 0.022f));

    // Multiplicador para que un Image "Sliced" con el sprite redondeado tenga el radio pedido.
    public static float MultiplicadorRadio(float radio)
    {
        return radio <= 0f ? 100f : RadioRedondeado / radio;
    }

    private static Texture2D NuevaTextura(int ancho, int alto)
    {
        var textura = new Texture2D(ancho, alto, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "KneeGuard_UI"
        };
        return textura;
    }

    private static Sprite CrearCirculo(int tam)
    {
        Texture2D textura = NuevaTextura(tam, tam);
        var pixeles = new Color32[tam * tam];
        float radio = tam * 0.5f;
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radio, radio));
            float alfa = Mathf.Clamp01(radio - d);   // borde suavizado de 1 px
            pixeles[y * tam + x] = new Color32(255, 255, 255, (byte)(alfa * 255));
        }
        textura.SetPixels32(pixeles);
        textura.Apply(false, true);
        return Sprite.Create(textura, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CrearAnillo(int tam, float grosorRelativo)
    {
        Texture2D textura = NuevaTextura(tam, tam);
        var pixeles = new Color32[tam * tam];
        float radio = tam * 0.5f;
        float grosor = Mathf.Max(2f, tam * grosorRelativo);
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radio, radio));
            float exterior = Mathf.Clamp01(radio - d);
            float interior = Mathf.Clamp01(d - (radio - grosor));
            pixeles[y * tam + x] = new Color32(255, 255, 255, (byte)(Mathf.Min(exterior, interior) * 255));
        }
        textura.SetPixels32(pixeles);
        textura.Apply(false, true);
        return Sprite.Create(textura, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CrearRedondeado()
    {
        int tam = TamRedondeado;
        int r = RadioRedondeado;
        Texture2D textura = NuevaTextura(tam, tam);
        var pixeles = new Color32[tam * tam];
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            // Distancia al centro de la esquina más cercana (0 dentro de la zona recta)
            float cx = Mathf.Clamp(x + 0.5f, r, tam - r);
            float cy = Mathf.Clamp(y + 0.5f, r, tam - r);
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
            float alfa = Mathf.Clamp01(r - d);
            pixeles[y * tam + x] = new Color32(255, 255, 255, (byte)(alfa * 255));
        }
        textura.SetPixels32(pixeles);
        textura.Apply(false, true);
        var borde = new Vector4(r, r, r, r);
        return Sprite.Create(textura, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, borde);
    }
}
