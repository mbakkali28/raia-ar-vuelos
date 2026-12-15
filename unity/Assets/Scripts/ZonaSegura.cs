using UnityEngine;

// Ajusta un RectTransform a Screen.safeArea perque la UI no quedi sota el notch
// ni sota la barra de navegacio del mobil.
[RequireComponent(typeof(RectTransform))]
public class ZonaSegura : MonoBehaviour
{
    Rect aplicada;
    Vector2Int pantalla;

    void Update()
    {
        Rect s = Screen.safeArea;
        if (s == aplicada && pantalla.x == Screen.width && pantalla.y == Screen.height) return;
        aplicada = s;
        pantalla = new Vector2Int(Screen.width, Screen.height);
        if (Screen.width <= 0 || Screen.height <= 0) return;
        RectTransform rt = (RectTransform)transform;
        rt.anchorMin = new Vector2(s.xMin / Screen.width, s.yMin / Screen.height);
        rt.anchorMax = new Vector2(s.xMax / Screen.width, s.yMax / Screen.height);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
