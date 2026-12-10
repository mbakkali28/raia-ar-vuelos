using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Script d'editor: crea per codi els prefabs, l'escena i tota la UI (Part B de la guia).
// Menu: RAIA > Crear escena vuelos
public static class CrearEscenaVuelos
{
    const string CARPETA_PREFABS = "Assets/Prefabs";
    const string CARPETA_MATERIALS = "Assets/Materials";
    const string ESCENA = "Assets/Scenes/Vuelos.unity";
    const string ESCENA_AR = "Assets/Scenes/VuelosAR.unity";
    const string IMATGE_TARGET = "Assets/Targets/RAIA_target.png";
    const float AMPLADA_TARGET = 1f;   // amplada de l'Image Target en unitats d'escena

    [MenuItem("RAIA/Crear escena vuelos")]
    public static void Crear() { Construir(false); }

    // Mateixa escena pero amb Vuforia: ARCamera + ImageTarget i el mapa com a fill del target (Part C de la guia)
    [MenuItem("RAIA/Crear escena vuelos AR")]
    public static void CrearAR() { Construir(true); }

    static void Construir(bool ar)
    {
        // 0. TextMeshPro necessita els seus recursos (font per defecte) abans de crear textos
        if (TMP_Settings.instance == null)
        {
            TMP_PackageResourceImporter.ImportResources(true, false, true);
            AssetDatabase.Refresh();
            Debug.LogWarning("RAIA: falten els recursos de TMP. Importa-los (Window > TextMeshPro > Import TMP Essential Resources) i torna a executar RAIA > Crear escena vuelos.");
            return;
        }

        Directory.CreateDirectory(CARPETA_PREFABS);
        Directory.CreateDirectory(CARPETA_MATERIALS);
        Directory.CreateDirectory("Assets/Scenes");

        // 1. Prefabs
        GameObject tileMap = CrearTileMapPrefab();
        GameObject destino = CrearEsferaPrefab("Destino", 0.12f, new Color(0.9f, 0.1f, 0.1f), true);
        destino.GetComponent<SphereCollider>();   // Collider necessari per a OnMouseDown
        GameObject punto = CrearEsferaPrefab("PuntoRuta", 0.05f, Color.white, false);

        // 2. Escena nova (cam + llum)
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera cam = Camera.main;
        if (ar) { cam.gameObject.name = "Main Camera (substituida per ARCamera)"; }
        cam.transform.position = new Vector3(0, 0, -10);
        cam.transform.rotation = Quaternion.identity;
        cam.orthographic = true;
        cam.orthographicSize = 4.5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.1f, 0.15f);

        GameObject mapaRoot = new GameObject("MapaRoot");
        GameObject gestor = new GameObject("Gestor");
        MapaMundoScript mapa = gestor.AddComponent<MapaMundoScript>();
        VuelosApi api = gestor.AddComponent<VuelosApi>();

        // 3. Canvas i EventSystem
        GameObject canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1280, 720);
        cs.matchWidthOrHeight = 0.5f;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        TMP_DefaultControls.Resources tr = new TMP_DefaultControls.Resources();
        tr.standard = Skin("UISprite.psd");
        tr.background = Skin("Background.psd");
        tr.inputField = Skin("InputFieldBackground.psd");
        tr.knob = Skin("Knob.psd");
        tr.checkmark = Skin("Checkmark.psd");
        tr.dropdown = Skin("DropdownArrow.psd");
        tr.mask = Skin("UIMask.psd");
        DefaultControls.Resources ur = new DefaultControls.Resources();
        ur.standard = tr.standard; ur.background = tr.background; ur.inputField = tr.inputField;
        ur.knob = tr.knob; ur.checkmark = tr.checkmark; ur.dropdown = tr.dropdown; ur.mask = tr.mask;

        Transform c = canvasGo.transform;
        // Textos (dalt a l'esquerra i panell dret)
        TMP_Text textoInfo = Text(c, "TextoInfo", "Info", 22, new Vector2(0, 1), new Vector2(15, -15), new Vector2(560, 60), TextAlignmentOptions.TopLeft);
        TMP_Text textoResultado = Text(c, "TextoResultado", "", 22, new Vector2(1, 1), new Vector2(-15, -390), new Vector2(290, 90), TextAlignmentOptions.TopLeft);
        TMP_Text osm = Text(c, "Atribucio", "© OpenStreetMap contributors", 14, new Vector2(0, 0), new Vector2(10, 10), new Vector2(300, 24), TextAlignmentOptions.BottomLeft);

        // Panell dret: aerolinia, tarifa, mes, botons i URL
        TMP_Dropdown dropdown = Colocar(TMP_DefaultControls.CreateDropdown(tr), c, "DropdownAerolinea", new Vector2(1, 1), new Vector2(-15, -20), new Vector2(290, 36)).GetComponent<TMP_Dropdown>();
        TMP_InputField inputTarifa = Colocar(TMP_DefaultControls.CreateInputField(tr), c, "InputTarifa", new Vector2(1, 1), new Vector2(-15, -66), new Vector2(290, 36)).GetComponent<TMP_InputField>();
        inputTarifa.contentType = TMP_InputField.ContentType.DecimalNumber;
        inputTarifa.placeholder.GetComponent<TMP_Text>().text = "Tarifa base (USD)";
        Text(c, "EtiquetaMes", "Mes (1-12)", 18, new Vector2(1, 1), new Vector2(-15, -108), new Vector2(290, 24), TextAlignmentOptions.TopLeft);
        Slider slider = Colocar(DefaultControls.CreateSlider(ur), c, "SliderMes", new Vector2(1, 1), new Vector2(-15, -134), new Vector2(290, 20)).GetComponent<Slider>();
        slider.minValue = 1; slider.maxValue = 12; slider.wholeNumbers = true; slider.value = 7;

        Button bPredir = Boto(c, tr, "BotoPredecir", "Predecir", new Vector2(-15, -170));
        Button bRegistrar = Boto(c, tr, "BotoRegistrar", "Registrar", new Vector2(-15, -226));
        Button bHistorial = Boto(c, tr, "BotoHistorial", "Ver historial", new Vector2(-15, -282));
        TMP_InputField inputUrl = Colocar(TMP_DefaultControls.CreateInputField(tr), c, "InputUrlApi", new Vector2(1, 0), new Vector2(-15, 15), new Vector2(290, 36)).GetComponent<TMP_InputField>();
        inputUrl.placeholder.GetComponent<TMP_Text>().text = "URL API (http://IP:8001)";
        inputUrl.text = "";

        // Panell de xat amb l'assistent Ollama (POST /xat), a baix a l'esquerra
        ClientXatApi xat = gestor.AddComponent<ClientXatApi>();
        GameObject scroll = Colocar(DefaultControls.CreateScrollView(ur), c, "ScrollXat", new Vector2(0, 0), new Vector2(10, 110), new Vector2(420, 220));
        ScrollRect sr = scroll.GetComponent<ScrollRect>();
        sr.horizontal = false;
        if (sr.horizontalScrollbar != null) Object.DestroyImmediate(sr.horizontalScrollbar.gameObject);
        sr.horizontalScrollbar = null;
        scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0.55f);
        RectTransform contingut = sr.content;
        Object.DestroyImmediate(contingut.GetComponent<Image>());
        foreach (Transform fill in contingut) Object.DestroyImmediate(fill.gameObject);
        contingut.anchorMin = new Vector2(0, 1); contingut.anchorMax = new Vector2(1, 1); contingut.pivot = new Vector2(0, 1);
        contingut.sizeDelta = Vector2.zero;
        TMP_Text textConversa = Text(contingut, "TextoConversa", "", 16, new Vector2(0, 1), Vector2.zero, Vector2.zero, TextAlignmentOptions.TopLeft);
        RectTransform rtc = textConversa.rectTransform;
        rtc.anchorMin = new Vector2(0, 1); rtc.anchorMax = new Vector2(1, 1); rtc.pivot = new Vector2(0, 1);
        rtc.offsetMin = new Vector2(6, 0); rtc.offsetMax = new Vector2(-6, 0);
        ContentSizeFitter csf = textConversa.gameObject.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        // el contingut ha de seguir l'alcada del text
        ContentSizeFitter csfC = contingut.gameObject.AddComponent<ContentSizeFitter>();
        csfC.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        contingut.gameObject.AddComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
        TMP_InputField inputXat = Colocar(TMP_DefaultControls.CreateInputField(tr), c, "InputXat", new Vector2(0, 0), new Vector2(10, 66), new Vector2(340, 36)).GetComponent<TMP_InputField>();
        inputXat.placeholder.GetComponent<TMP_Text>().text = "Pregunta a l'assistent...";
        GameObject bEnviarGo = Colocar(TMP_DefaultControls.CreateButton(tr), c, "BotoEnviarXat", new Vector2(0, 0), new Vector2(355, 66), new Vector2(85, 36));
        bEnviarGo.GetComponentInChildren<TMP_Text>().text = "Enviar";
        GameObject bNovaGo = Colocar(TMP_DefaultControls.CreateButton(tr), c, "BotoNovaConversa", new Vector2(0, 0), new Vector2(10, 338), new Vector2(140, 28));
        bNovaGo.GetComponentInChildren<TMP_Text>().text = "Nova conversa";
        bNovaGo.GetComponentInChildren<TMP_Text>().fontSize = 14;
        xat.campPregunta = inputXat;
        xat.botoEnviar = bEnviarGo.GetComponent<Button>();
        xat.botoNovaConversa = bNovaGo.GetComponent<Button>();
        xat.textConversa = textConversa;
        xat.textoResultado = textoResultado;
        UnityEventTools.AddPersistentListener(xat.botoEnviar.onClick, xat.EnviarPregunta);
        UnityEventTools.AddPersistentListener(xat.botoNovaConversa.onClick, xat.NovaConversa);

        // 4. Referencies (camps privats [SerializeField]) i OnClick persistents
        SerializedObject soMapa = new SerializedObject(mapa);
        soMapa.FindProperty("tileMapPrefab").objectReferenceValue = tileMap;
        soMapa.FindProperty("mapaRoot").objectReferenceValue = mapaRoot.transform;
        soMapa.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject soApi = new SerializedObject(api);
        soApi.FindProperty("mapaRoot").objectReferenceValue = mapaRoot.transform;
        soApi.FindProperty("destinoPrefab").objectReferenceValue = destino;
        soApi.FindProperty("puntoRutaPrefab").objectReferenceValue = punto;
        soApi.FindProperty("textoInfo").objectReferenceValue = textoInfo;
        soApi.FindProperty("textoResultado").objectReferenceValue = textoResultado;
        soApi.FindProperty("dropdownAerolinea").objectReferenceValue = dropdown;
        soApi.FindProperty("inputTarifa").objectReferenceValue = inputTarifa;
        soApi.FindProperty("sliderMes").objectReferenceValue = slider;
        soApi.ApplyModifiedPropertiesWithoutUndo();

        UnityEventTools.AddPersistentListener(bPredir.onClick, api.Predir);
        UnityEventTools.AddPersistentListener(bRegistrar.onClick, api.Registrar);
        UnityEventTools.AddPersistentListener(bHistorial.onClick, api.VeureHistorial);
        UnityEventTools.AddPersistentListener(inputUrl.onEndEdit, api.CanviarUrl);

        // 5. Android: l'API local es http (sense HTTPS)
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

        // 5b. Realitat augmentada amb Vuforia (nomes a l'escena AR)
        if (ar) MuntarVuforia(mapaRoot.transform, cam.gameObject);

        // 6. Guardar escena i afegir-la al Build (la AR primera: es la que es vol al mobil)
        string path = ar ? ESCENA_AR : ESCENA;
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        bool teAr = File.Exists(ESCENA_AR), teNormal = File.Exists(ESCENA);
        var llista = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        if (teAr) llista.Add(new EditorBuildSettingsScene(ESCENA_AR, true));
        if (teNormal) llista.Add(new EditorBuildSettingsScene(ESCENA, true));
        EditorBuildSettings.scenes = llista.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("RAIA: escena creada a " + path);
    }

    // ---------- Vuforia (SDK 11.4.4): fa el mateix que els menus GameObject > Vuforia Engine ----------
    static void MuntarVuforia(Transform mapaRoot, GameObject cameraNormal)
    {
        // Treiem la Main Camera (el PDF "First AR App": desactivar Main Camera i afegir ARCamera)
        UnityEngine.Object.DestroyImmediate(cameraNormal);
        if (!EditorApplication.ExecuteMenuItem("GameObject/Vuforia Engine/AR Camera") ||
            !EditorApplication.ExecuteMenuItem("GameObject/Vuforia Engine/Image Target"))
            throw new System.Exception("No trobo els menus de Vuforia: cal importar el paquet de Vuforia (Packages/manifest.json).");
        GameObject arCamera = GameObject.Find("ARCamera");
        arCamera.tag = "MainCamera";   // perque Camera.main apunti a l'ARCamera
        GameObject target = GameObject.Find("ImageTarget");
        target.transform.position = Vector3.zero;

        // La textura del target: ha de ser llegible i sense compressio perque Vuforia en llegeixi els pixels
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(IMATGE_TARGET);
        ti.isReadable = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.maxTextureSize = 2048;
        ti.SaveAndReimport();
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(IMATGE_TARGET);

        // Camps serialitzats d'ImageTargetBehaviour (tipus INSTANT = imatge a partir d'una textura)
        Component itb = target.GetComponents<Component>().First(c => c != null && c.GetType().Name == "ImageTargetBehaviour");
        SerializedObject so = new SerializedObject(itb);
        so.FindProperty("mRuntimeTexture").objectReferenceValue = tex;
        so.FindProperty("mWidth").floatValue = AMPLADA_TARGET;
        so.FindProperty("mHeight").floatValue = AMPLADA_TARGET * tex.height / tex.width;
        so.FindProperty("mAspectRatio").floatValue = (float)tex.height / tex.width;
        so.FindProperty("mTrackableName").stringValue = "RAIA_target";
        so.ApplyModifiedPropertiesWithoutUndo();

        // MapaRoot fill de l'ImageTarget: el mapa esta al pla XY i el target al pla XZ => rotacio X = 90.
        // 8 tiles = 8 unitats => escala = amplada del target / 8
        mapaRoot.SetParent(target.transform, false);
        mapaRoot.localPosition = Vector3.zero;
        mapaRoot.localRotation = Quaternion.Euler(90, 0, 0);
        mapaRoot.localScale = Vector3.one * (AMPLADA_TARGET / 8f);
        // La llicencia NO s'escriu aqui: s'enganxa a ARCamera > Open Vuforia Engine configuration > License Key.
    }

    // Per a la linia d'ordres: Unity -batchmode -executeMethod CrearEscenaVuelos.CrearBatch
    public static void CrearBatch()
    {
        Crear();
        EditorApplication.Exit(0);
    }

    // Unity -batchmode -executeMethod CrearEscenaVuelos.CrearARBatch
    public static void CrearARBatch()
    {
        CrearAR();
        EditorApplication.Exit(0);
    }

    // ---------- ajudes ----------
    static Sprite Skin(string nom) { return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/" + nom); }

    static Material MaterialUnlit(string nom, Color color)
    {
        string path = CARPETA_MATERIALS + "/" + nom + ".mat";
        Material existent = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existent != null) return existent;
        Material m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.color = color;
        AssetDatabase.CreateAsset(m, path);
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }

    static GameObject GuardarPrefab(GameObject go, string nom)
    {
        string path = CARPETA_PREFABS + "/" + nom + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject CrearTileMapPrefab()
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "TileMap";
        Object.DestroyImmediate(q.GetComponent<MeshCollider>());   // els tiles no han de tapar els clics
        q.GetComponent<MeshRenderer>().sharedMaterial = MaterialUnlit("TileMap", Color.white);
        return GuardarPrefab(q, "TileMap");
    }

    static GameObject CrearEsferaPrefab(string nom, float escala, Color color, bool collider)
    {
        GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        s.name = nom;
        s.transform.localScale = Vector3.one * escala;
        s.GetComponent<MeshRenderer>().sharedMaterial = MaterialUnlit(nom, color);
        if (!collider) Object.DestroyImmediate(s.GetComponent<SphereCollider>());
        if (nom == "Destino") s.AddComponent<DestinoScript>();
        else s.AddComponent<RoutePointScript>();
        return GuardarPrefab(s, nom);
    }

    static GameObject Colocar(GameObject go, Transform pare, string nom, Vector2 ancora, Vector2 pos, Vector2 mida)
    {
        go.name = nom;
        go.transform.SetParent(pare, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = ancora; rt.anchorMax = ancora; rt.pivot = ancora;
        rt.anchoredPosition = pos; rt.sizeDelta = mida;
        return go;
    }

    static TMP_Text Text(Transform pare, string nom, string text, float mida, Vector2 ancora, Vector2 pos, Vector2 size, TextAlignmentOptions alin)
    {
        GameObject go = new GameObject(nom, typeof(RectTransform), typeof(TextMeshProUGUI));
        Colocar(go, pare, nom, ancora, pos, size);
        TMP_Text t = go.GetComponent<TMP_Text>();
        t.text = text; t.fontSize = mida; t.alignment = alin; t.color = Color.white;
        return t;
    }

    static Button Boto(Transform pare, TMP_DefaultControls.Resources r, string nom, string text, Vector2 pos)
    {
        GameObject go = Colocar(TMP_DefaultControls.CreateButton(r), pare, nom, new Vector2(1, 1), pos, new Vector2(290, 46));
        go.GetComponentInChildren<TMP_Text>().text = text;
        return go.GetComponent<Button>();
    }
}
