using UnityEngine;

// Colores, tamaños y textos comunes de la interfaz de KneeGuard.
// Todas las medidas están en unidades del Canvas de referencia (1080 x 1920, ajuste por ancho).
public static class KGTheme
{
    // Paleta
    public static readonly Color Fondo = Hex("171614");
    public static readonly Color Tarjeta = Hex("21201D");
    public static readonly Color TarjetaElevada = Hex("2A2926");
    public static readonly Color Borde = Hex("444342");
    public static readonly Color TextoPrincipal = Hex("FAFAFA");
    public static readonly Color TextoSecundario = Hex("A3A2A0");
    public static readonly Color RiesgoAlto = Hex("C8372D");
    public static readonly Color RiesgoMedio = Hex("D4900F");
    public static readonly Color RiesgoBajo = Hex("2F9E66");
    public static readonly Color CespedClaro = Hex("2E6B47");
    public static readonly Color CespedOscuro = Hex("29613F");
    public static readonly Color LineaCampo = new Color(1f, 1f, 1f, 0.55f);
    public static readonly Color Velo = new Color(0f, 0f, 0f, 0.6f);

    // Espaciado y tamaños
    public const float Margen = 48f;
    public const float Espacio = 24f;
    public const float RadioTarjeta = 40f;
    public const float RadioBoton = 36f;
    public const float AltoBotonPrincipal = 136f;
    public const float AltoBotonSecundario = 120f;
    public const float DiametroJugador = 136f;   // unos 45-50 dp en un móvil de 1080 px de ancho

    // Tipografía
    public const float TamTitulo = 64f;
    public const float TamSubtitulo = 36f;
    public const float TamCuerpo = 40f;
    public const float TamPequeno = 32f;
    public const float TamBoton = 44f;
    public const float TamValor = 60f;

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color color);
        return color;
    }

    public static Color ColorRiesgo(string semaforo)
    {
        switch (semaforo)
        {
            case "ALTO": return RiesgoAlto;
            case "MEDIO": return RiesgoMedio;
            default: return RiesgoBajo;
        }
    }

    public static string TextoRiesgo(string semaforo)
    {
        switch (semaforo)
        {
            case "ALTO": return "Riesgo alto";
            case "MEDIO": return "Riesgo medio";
            default: return "Riesgo bajo";
        }
    }

    public static string NombrePosicion(string posicion)
    {
        switch (posicion)
        {
            case "Goalkeeper": return "Portero";
            case "Defender": return "Defensa";
            case "Midfield": return "Centrocampista";
            case "Attack": return "Delantero";
            default: return "Sin posición";
        }
    }

    // "Evan Ferguson (648046)" -> "Evan Ferguson"
    public static string NombreLimpio(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return "Jugador";
        int parentesis = nombre.IndexOf(" (", System.StringComparison.Ordinal);
        return (parentesis > 0 ? nombre.Substring(0, parentesis) : nombre).Trim();
    }

    // "Evan Ferguson" -> "E. Ferguson"
    public static string NombreCorto(string nombre)
    {
        string limpio = NombreLimpio(nombre);
        string[] partes = limpio.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length < 2) return limpio;
        return partes[0].Substring(0, 1) + ". " + partes[partes.Length - 1];
    }

    // "Evan Ferguson" -> "EF"
    public static string Iniciales(string nombre)
    {
        string limpio = NombreLimpio(nombre);
        string[] partes = limpio.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length == 0) return "?";
        if (partes.Length == 1) return partes[0].Substring(0, Mathf.Min(2, partes[0].Length)).ToUpperInvariant();
        return (partes[0].Substring(0, 1) + partes[partes.Length - 1].Substring(0, 1)).ToUpperInvariant();
    }

    // 50000000 -> "50 M€", 300000 -> "300 k€"
    public static string Valor(double euros)
    {
        if (euros <= 0) return "valor desconocido";
        var invariante = System.Globalization.CultureInfo.InvariantCulture;
        if (euros >= 1_000_000)
            return (euros / 1_000_000).ToString(euros >= 10_000_000 ? "0" : "0.#", invariante).Replace('.', ',') + " M€";
        return (euros / 1_000).ToString("0", invariante) + " k€";
    }
}
