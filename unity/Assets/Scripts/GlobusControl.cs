using UnityEngine;
using UnityEngine.EventSystems;

// Control tactil del globus (tambe amb ratoli a l'editor):
//  - arrossegar amb un dit: girar el globus
//  - pessigar amb dos dits (o roda del ratoli): zoom
//  - tocar una ciutat: seleccionar-la (es tria el marcador visible mes proper al dit)
// A l'AR el globus sempre mira cap a la camera (nomes gira sobre l'eix vertical del target).
public class GlobusControl : MonoBehaviour
{
    [SerializeField] GlobusScript globus;
    [SerializeField] float grausPerPixel = 0.25f;
    [SerializeField] float zoomMin = 0.5f;
    [SerializeField] float zoomMax = 3f;
    [SerializeField] float radiTocPx = 60f;        // distancia maxima (pixels a 160 dpi) per triar una ciutat
    [SerializeField] float pixelsMovimentToc = 18f;
    [SerializeField] bool mirarCamera = true;

    Quaternion rotacioUsuari = Quaternion.identity;
    Quaternion? rotacioObjectiu;
    Vector3 escalaInicial;
    float zoom = 1f;

    // estat del gest
    bool arrossegant;
    bool potSerToc;
    Vector2 iniciGest;
    Vector2 ultimaPos;
    float distanciaPessic;

    public float Zoom { get { return zoom; } }
    public Quaternion RotacioUsuari { get { return rotacioUsuari; } }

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
        if (Input.touchCount >= 2) GestPessic();
        else if (Input.touchCount == 1) GestDit(Input.GetTouch(0));
        else GestRatoli();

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
        // Gir nomes sobre la normal del target: el globus no s'inclina quan es mou el mobil
        Vector3 amunt = transform.parent.up;
        Vector3 capCamera = Vector3.ProjectOnPlane(Camera.main.transform.position - transform.position, amunt);
        if (capCamera.sqrMagnitude > 1e-6f)
            transform.rotation = Quaternion.LookRotation(-capCamera.normalized, amunt);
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
    void GestDit(Touch t)
    {
        if (t.phase == TouchPhase.Began)
        {
            arrossegant = !SobreUI(t.fingerId);
            potSerToc = arrossegant;
            iniciGest = ultimaPos = t.position;
            return;
        }
        if (!arrossegant) return;
        if (t.phase == TouchPhase.Moved)
        {
            if (Vector2.Distance(t.position, iniciGest) > pixelsMovimentToc * EscalaDpi()) potSerToc = false;
            if (!potSerToc) Girar(t.position - ultimaPos);
            ultimaPos = t.position;
        }
        else if (t.phase == TouchPhase.Ended)
        {
            if (potSerToc) Tocar(t.position);
            arrossegant = false;
        }
        else if (t.phase == TouchPhase.Canceled) arrossegant = false;
    }

    void GestPessic()
    {
        arrossegant = false;   // en acabar el pessic no es confon amb un toc
        Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
        float d = Vector2.Distance(a.position, b.position);
        if (a.phase == TouchPhase.Began || b.phase == TouchPhase.Began || distanciaPessic <= 0f)
        {
            distanciaPessic = d;
            return;
        }
        if (d > 1f) CanviarZoom(d / distanciaPessic);
        distanciaPessic = d;
    }

    void GestRatoli()
    {
        distanciaPessic = 0f;
        Vector2 pos = Input.mousePosition;
        if (Input.GetMouseButtonDown(0))
        {
            arrossegant = !SobreUI(-1);
            potSerToc = arrossegant;
            iniciGest = ultimaPos = pos;
        }
        else if (Input.GetMouseButton(0) && arrossegant)
        {
            if (Vector2.Distance(pos, iniciGest) > pixelsMovimentToc) potSerToc = false;
            if (!potSerToc) Girar(pos - ultimaPos);
            ultimaPos = pos;
        }
        else if (Input.GetMouseButtonUp(0) && arrossegant)
        {
            if (potSerToc) Tocar(pos);
            arrossegant = false;
        }
        float roda = Input.mouseScrollDelta.y;
        if (Mathf.Abs(roda) > 0.01f && !SobreUI(-1)) CanviarZoom(1f + roda * 0.1f);
    }

    void Tocar(Vector2 pos)
    {
        DestinoScript d = DestinoMesProper(pos);
        if (d == null) return;
        VuelosApi api = FindFirstObjectByType<VuelosApi>();
        if (api != null) api.SeleccionarDestino(d.iata);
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
