using UnityEngine;
using UnityEngine.EventSystems;

// Control tactil del globus (tambe amb ratoli a l'editor):
//  - tocar amb un dit: seleccionar la ciutat mes propera (el globus queda estatic)
//  - arrossegar amb dos dits (o boto dret del ratoli): girar el globus
//  - pessigar amb dos dits (o roda del ratoli): zoom
public class GlobusControl : MonoBehaviour
{
    [SerializeField] GlobusScript globus;
    [SerializeField] float grausPerPixel = 0.25f;
    [SerializeField] float zoomMin = 0.5f;
    [SerializeField] float zoomMax = 3f;
    [SerializeField] float radiTocPx = 60f;        // distancia maxima (pixels a 160 dpi) per triar una ciutat
    [SerializeField] float pixelsMovimentToc = 18f;
    [SerializeField] bool mirarCamera = false;     // desactivat per defecte: evita vibracions amb el tracking AR

    Quaternion rotacioUsuari = Quaternion.identity;
    Quaternion? rotacioObjectiu;
    Vector3 escalaInicial;
    float zoom = 1f;

    // estat del gest
    bool arrossegantRatoli;
    bool potSerToc;
    bool enDosDits;
    bool dosDitsSobreUI;
    bool bloquejarTocFinsAlliberar;
    Vector2 iniciGest;
    Vector2 ultimaPos;
    Vector2 ultimPuntMig;
    float distanciaPessic;

    public float Zoom { get { return zoom; } }
    public Quaternion RotacioUsuari { get { return rotacioUsuari; } }
    public bool MirarCamera { get { return mirarCamera; } }

    void Start()
    {
        escalaInicial = transform.localScale;
        if (globus == null) globus = GetComponent<GlobusScript>();
        // Comencem mirant Madrid
        rotacioUsuari = GeoUtil.RotacioPerMirar(GeoUtil.MadridLat, GeoUtil.MadridLon);
        AplicarRotacio();
    }

    void Update()
    {
        if (Input.touchCount >= 2) GestDosDits();
        else if (Input.touchCount == 1)
        {
            enDosDits = false;
            distanciaPessic = 0f;
            GestDit(Input.GetTouch(0));
        }
        else
        {
            enDosDits = false;
            bloquejarTocFinsAlliberar = false;
            distanciaPessic = 0f;
            GestRatoli();
        }

        if (rotacioObjectiu.HasValue)
        {
            rotacioUsuari = Quaternion.Slerp(rotacioUsuari, rotacioObjectiu.Value, 1f - Mathf.Exp(-6f * Time.deltaTime));
            if (Quaternion.Angle(rotacioUsuari, rotacioObjectiu.Value) < 0.2f)
            {
                rotacioUsuari = rotacioObjectiu.Value;
                rotacioObjectiu = null;
            }
        }
        AplicarRotacio();
    }

    void LateUpdate()
    {
        if (!mirarCamera || Camera.main == null || transform.parent == null) return;
        // Si s'activa manualment, suavitzem i apliquem zona morta per evitar vibracions prop de la vertical
        Vector3 amunt = transform.parent.up;
        Vector3 capCamera = Vector3.ProjectOnPlane(Camera.main.transform.position - transform.position, amunt);
        if (capCamera.sqrMagnitude > 0.04f)
        {
            Quaternion objectiu = Quaternion.LookRotation(-capCamera.normalized, amunt);
            transform.rotation = Quaternion.Slerp(transform.rotation, objectiu, 1f - Mathf.Exp(-8f * Time.deltaTime));
        }
    }

    // ---------- API publica ----------
    public void GirarCap(double lat, double lon)
    {
        rotacioObjectiu = GeoUtil.RotacioPerMirar(lat, lon);
    }

    public void Girar(Vector2 deltaPixels)
    {
        rotacioObjectiu = null;
        float k = grausPerPixel * EscalaDpi();
        rotacioUsuari = Quaternion.Euler(deltaPixels.y * k, -deltaPixels.x * k, 0f) * rotacioUsuari;
        AplicarRotacio();
    }

    public void CanviarZoom(float factor)
    {
        zoom = Mathf.Clamp(zoom * factor, zoomMin, zoomMax);
        transform.localScale = escalaInicial * zoom;
    }

    public DestinoScript DestinoMesProper(Vector2 posPantalla)
    {
        Camera cam = Camera.main;
        if (cam == null || globus == null) return null;
        DestinoScript millor = null;
        float millorDist = radiTocPx * EscalaDpi();
        Vector3 centre = globus.Terra.position;
        foreach (DestinoScript d in globus.Destins)
        {
            if (d == null || !d.gameObject.activeInHierarchy) continue;
            Vector3 p = d.transform.position;
            if (Vector3.Dot(p - centre, cam.transform.position - p) <= 0f) continue;   // cara oculta
            Vector3 s = cam.WorldToScreenPoint(p);
            if (s.z <= 0f) continue;
            float dist = Vector2.Distance(posPantalla, new Vector2(s.x, s.y));
            if (dist < millorDist) { millorDist = dist; millor = d; }
        }
        return millor;
    }

    // ---------- gestos ----------
    // Un dit: el globus es queda estatic; nomes detecta un toc net sobre una ciutat.
    void GestDit(Touch t)
    {
        if (bloquejarTocFinsAlliberar)
        {
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                bloquejarTocFinsAlliberar = false;
            return;
        }
        if (t.phase == TouchPhase.Began)
        {
            potSerToc = !SobreUI(t.fingerId);
            iniciGest = t.position;
            return;
        }
        if (!potSerToc) return;
        if (t.phase == TouchPhase.Moved)
        {
            if (Vector2.Distance(t.position, iniciGest) > pixelsMovimentToc * EscalaDpi())
                potSerToc = false;
        }
        else if (t.phase == TouchPhase.Ended)
        {
            if (potSerToc) Tocar(t.position);
            potSerToc = false;
        }
        else if (t.phase == TouchPhase.Canceled) potSerToc = false;
    }

    // Dos dits: moure el punt mig gira el globus; separar/juntar els dits fa zoom.
    void GestDosDits()
    {
        potSerToc = false;
        bloquejarTocFinsAlliberar = true;
        Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
        Vector2 mig = (a.position + b.position) * 0.5f;
        float d = Vector2.Distance(a.position, b.position);
        if (!enDosDits || a.phase == TouchPhase.Began || b.phase == TouchPhase.Began)
        {
            dosDitsSobreUI = SobreUI(a.fingerId) || SobreUI(b.fingerId);
            ultimPuntMig = mig;
            distanciaPessic = d;
            enDosDits = true;
            return;
        }
        if (dosDitsSobreUI) return;
        Vector2 delta = mig - ultimPuntMig;
        if (delta.sqrMagnitude > 0.01f) Girar(delta);
        if (d > 1f && distanciaPessic > 1f) CanviarZoom(d / distanciaPessic);
        ultimPuntMig = mig;
        distanciaPessic = d;
    }

    // Ratoli a l'editor: clic esquerre selecciona punt sense girar; clic dret arrossega per girar; roda zoom.
    void GestRatoli()
    {
        Vector2 pos = Input.mousePosition;
        if (Input.GetMouseButtonDown(0))
        {
            potSerToc = !SobreUI(-1);
            iniciGest = pos;
        }
        else if (Input.GetMouseButton(0) && potSerToc)
        {
            if (Vector2.Distance(pos, iniciGest) > pixelsMovimentToc) potSerToc = false;
        }
        else if (Input.GetMouseButtonUp(0))
        {
            if (potSerToc) Tocar(pos);
            potSerToc = false;
        }

        if (Input.GetMouseButtonDown(1))
        {
            arrossegantRatoli = !SobreUI(-1);
            ultimaPos = pos;
        }
        else if (Input.GetMouseButton(1) && arrossegantRatoli)
        {
            Girar(pos - ultimaPos);
            ultimaPos = pos;
        }
        else if (Input.GetMouseButtonUp(1)) arrossegantRatoli = false;

        float roda = Input.mouseScrollDelta.y;
        if (Mathf.Abs(roda) > 0.01f && !SobreUI(-1)) CanviarZoom(1f + roda * 0.1f);
    }

    void Tocar(Vector2 pos)
    {
        DestinoScript d = DestinoMesProper(pos);
        if (d == null) return;
        VuelosApi api = FindFirstObjectByType<VuelosApi>();
        if (api != null) api.SeleccionarDestinoDesdeGlobus(d.iata);
    }

    void AplicarRotacio()
    {
        if (globus != null && globus.Terra != null) globus.Terra.localRotation = rotacioUsuari;
    }

    static bool SobreUI(int dit)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;
        return dit < 0 ? es.IsPointerOverGameObject() : es.IsPointerOverGameObject(dit);
    }

    static float EscalaDpi()
    {
        return Screen.dpi > 0 ? Mathf.Max(1f, Screen.dpi / 160f) : 1f;
    }
}
