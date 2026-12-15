using UnityEngine;
using UnityEngine.EventSystems;

// Panell inferior que es pot arrossegar amunt i avall (com els "bottom sheets" dels mobils).
// Va a la capcalera del panell: arrossegar mou el panell, tocar alterna obert/tancat.
// Plegat nomes es veu la capcalera (alcadaPlegat); obert es veu tot.
public class PanellArrossegable : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    [SerializeField] RectTransform panell;      // ancorat a baix, pivot (0.5, 0)
    [SerializeField] float alcadaPlegat = 380f; // unitats del Canvas
    [SerializeField] bool obertAlComencar = false;

    Canvas canvas;
    float objectiu;
    bool arrossegant;

    public bool Obert { get { return Mathf.Approximately(objectiu, PosObert()); } }

    void Start()
    {
        canvas = GetComponentInParent<Canvas>();
        objectiu = obertAlComencar ? PosObert() : PosPlegat();
        panell.anchoredPosition = new Vector2(panell.anchoredPosition.x, objectiu);
    }

    float PosObert() { return 0f; }
    float PosPlegat() { return -Mathf.Max(0f, panell.rect.height - alcadaPlegat); }

    public void Obrir() { objectiu = PosObert(); }
    public void Plegar() { objectiu = PosPlegat(); }
    public void Alternar() { if (Obert) Plegar(); else Obrir(); }

    void Update()
    {
        if (arrossegant) return;
        Vector2 p = panell.anchoredPosition;
        p.y = Mathf.Lerp(p.y, objectiu, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        if (Mathf.Abs(p.y - objectiu) < 0.5f) p.y = objectiu;
        panell.anchoredPosition = p;
    }

    public void OnBeginDrag(PointerEventData e) { arrossegant = true; }

    public void OnDrag(PointerEventData e)
    {
        float escala = canvas != null ? canvas.scaleFactor : 1f;
        Vector2 p = panell.anchoredPosition;
        p.y = Mathf.Clamp(p.y + e.delta.y / escala, PosPlegat(), PosObert());
        panell.anchoredPosition = p;
    }

    public void OnEndDrag(PointerEventData e)
    {
        arrossegant = false;
        float y = panell.anchoredPosition.y;
        // si es llanca amb forca mana la direccio; si no, el mes proper
        if (Mathf.Abs(e.delta.y) > 8f) objectiu = e.delta.y > 0 ? PosObert() : PosPlegat();
        else objectiu = (y - PosPlegat()) > (PosObert() - y) ? PosObert() : PosPlegat();
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (!e.dragging) Alternar();
    }
}
