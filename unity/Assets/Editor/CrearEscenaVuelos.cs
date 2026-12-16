using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Script d'editor: crea per codi els prefabs, l'escena i tota la UI.
// Menu: RAIA > Crear escena vuelos (PC) i RAIA > Crear escena vuelos AR (mobil amb Vuforia).
// La UI esta pensada per al mobil en vertical: barra d'estat a dalt i un panell inferior arrossegable.
public static class CrearEscenaVuelos
{
    const string CARPETA_PREFABS = "Assets/Prefabs";
    const string CARPETA_MATERIALS = "Assets/Materials";
    const string ESCENA = "Assets/Scenes/Vuelos.unity";
    const string ESCENA_AR = "Assets/Scenes/VuelosAR.unity";
    const string IMATGE_TARGET = "Assets/Targets/RAIA_target.png";
    const string TEXTURA_TERRA = "Assets/Textures/terra_nasa.jpg";   // NASA Blue Marble (domini public)
    const float AMPLADA_TARGET = 1f;   // amplada de l'Image Target en unitats d'escena

    // Mides de la UI (Canvas de referencia 1080 x 1920)
    const float MARGE = 30f;
    const float FONT = 40f;
    const float ALCADA_CONTROL = 110f;
    const float ALCADA_PANELL = 1150f;
    const float ALCADA_CAPCALERA = 400f;

    static readonly Color FonsPanell = new Color(0.07f, 0.09f, 0.14f, 0.92f);
    static readonly Color FonsBarra = new Color(0.07f, 0.09f, 0.14f, 0.75f);
    static readonly Color ColorBoto = new Color(0.18f, 0.42f, 0.85f, 1f);

    [MenuItem("RAIA/Crear escena vuelos")]
    public static void Crear() { Construir(false); }

    // Mateixa escena pero amb Vuforia: ARCamera + ImageTarget i el globus com a fill del target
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

        // 1. Materials i prefabs
        Material terra = MaterialTerra();
        Material ruta = MaterialUnlit("Ruta", Color.white);
        GameObject destino = CrearEsferaPrefab("Destino", new Color(0.95f, 0.2f, 0.2f), true);
        GameObject origen = CrearEsferaPrefab("Origen", new Color(1f, 0.85f, 0.1f), false);

        // 2. Escena nova (camera + llum)
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera cam = Camera.main;
        cam.transform.position = new Vector3(0, -0.35f, -5.2f);
        cam.transform.rotation = Quaternion.identity;
        cam.orthographic = false;
        cam.fieldOfView = 45f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.04f, 0.08f);

        // Globus: "Globus" es el pivot (zoom i orientacio cap a la camera), "Terra" el que gira l'usuari
        GameObject globusGo = new GameObject("Globus");
        globusGo.transform.position = new Vector3(0, 0.55f, 0);
        GlobusScript globus = globusGo.AddComponent<GlobusScript>();
        GlobusControl control = globusGo.AddComponent<GlobusControl>();
        SerializedObject soG = new SerializedObject(globus);
        soG.FindProperty("materialTerra").objectReferenceValue = terra;
        soG.FindProperty("materialRuta").objectReferenceValue = ruta;
        soG.FindProperty("destinoPrefab").objectReferenceValue = destino;
        soG.FindProperty("origenPrefab").objectReferenceValue = origen;
        soG.ApplyModifiedPropertiesWithoutUndo();
        SerializedObject soC = new SerializedObject(control);
        soC.FindProperty("globus").objectReferenceValue = globus;
        soC.ApplyModifiedPropertiesWithoutUndo();

        GameObject gestor = new GameObject("Gestor");
        VuelosApi api = gestor.AddComponent<VuelosApi>();

        // 3. Canvas i EventSystem
        GameObject canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1080, 1920);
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

        // Tot dins la zona segura (notch i barra de navegacio)
        RectTransform zona = Rect("ZonaSegura", canvasGo.transform);
        Estirar(zona, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        zona.gameObject.AddComponent<ZonaSegura>();

        // --- Barra superior: estat de la connexio + boto per obrir la configuracio
        RectTransform barra = Panell("BarraSuperior", zona, FonsBarra);
        Estirar(barra, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -130), new Vector2(0, 0));
        TMP_Text textoEstat = Text(barra, "TextoEstat", "Connectant...", 34, TextAlignmentOptions.MidlineLeft);
        Estirar(textoEstat.rectTransform, Vector2.zero, Vector2.one, new Vector2(MARGE, 0), new Vector2(-320, 0));
        Button bConfig = Boto(barra, tr, "BotoConnexio", "Connexió", 34);
        Estirar((RectTransform)bConfig.transform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-300, 15), new Vector2(-MARGE, -15));

        // --- Configuracio de la URL (amagada si ja connecta)
        RectTransform conn = Panell("PanellConnexio", zona, FonsPanell);
        Estirar(conn, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -290), new Vector2(0, -140));
        TMP_InputField inputUrl = TMP_DefaultControls.CreateInputField(tr).GetComponent<TMP_InputField>();
        Configurar(inputUrl.gameObject, conn, "InputUrlApi");
        Estirar((RectTransform)inputUrl.transform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(MARGE, 20), new Vector2(-330, -20));
        EstilInput(inputUrl, "http://100.x.y.z:8001");
        inputUrl.contentType = TMP_InputField.ContentType.Standard;
        inputUrl.keyboardType = TouchScreenKeyboardType.URL;
        Button bConnectar = Boto(conn, tr, "BotoConnectar", "Connectar", FONT);
        Estirar((RectTransform)bConnectar.transform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-300, 20), new Vector2(-MARGE, -20));

        // --- Panell inferior arrossegable
        RectTransform panell = Panell("Panell", zona, FonsPanell);
        panell.anchorMin = new Vector2(0, 0); panell.anchorMax = new Vector2(1, 0); panell.pivot = new Vector2(0.5f, 0);
        panell.sizeDelta = new Vector2(0, ALCADA_PANELL);
        panell.anchoredPosition = Vector2.zero;

        // Capcalera: nansa (arrossegar / tocar) amb el text de la ruta, botons i resultat
        RectTransform nansa = Panell("Nansa", panell, new Color(0, 0, 0, 0));
        Estirar(nansa, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -150), Vector2.zero);
        RectTransform barreta = Panell("Barreta", nansa, new Color(1, 1, 1, 0.5f));
        barreta.anchorMin = barreta.anchorMax = new Vector2(0.5f, 1); barreta.pivot = new Vector2(0.5f, 1);
        barreta.sizeDelta = new Vector2(160, 14); barreta.anchoredPosition = new Vector2(0, -18);
        barreta.GetComponent<Image>().raycastTarget = false;
        TMP_Text textoInfo = Text(nansa, "TextoInfo", "Carregant destinacions...", 42, TextAlignmentOptions.Midline);
        textoInfo.fontStyle = FontStyles.Bold;
        Estirar(textoInfo.rectTransform, Vector2.zero, Vector2.one, new Vector2(MARGE, 0), new Vector2(-MARGE, -40));
        PanellArrossegable arrossegable = nansa.gameObject.AddComponent<PanellArrossegable>();
        SerializedObject soP = new SerializedObject(arrossegable);
        soP.FindProperty("panell").objectReferenceValue = panell;
        soP.FindProperty("alcadaPlegat").floatValue = ALCADA_CAPCALERA;
        soP.ApplyModifiedPropertiesWithoutUndo();

        RectTransform files = Rect("Botons", panell);
        Estirar(files, new Vector2(0, 1), new Vector2(1, 1), new Vector2(MARGE, -270), new Vector2(-MARGE, -160));
        HorizontalLayoutGroup hl = files.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 20; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
        hl.childControlWidth = true; hl.childControlHeight = true;
        Button bPredir = Boto(files, tr, "BotoPredecir", "Predir", FONT);
        Button bRegistrar = Boto(files, tr, "BotoRegistrar", "Registrar", FONT);
        Button bHistorial = Boto(files, tr, "BotoHistorial", "Historial", FONT);
        TMP_Text textoResultado = Text(panell, "TextoResultado", "", 36, TextAlignmentOptions.Midline);
        Estirar(textoResultado.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(MARGE, -ALCADA_CAPCALERA), new Vector2(-MARGE, -280));
        textoResultado.enableAutoSizing = true; textoResultado.fontSizeMin = 24; textoResultado.fontSizeMax = 36;

        // Cos amb scroll: parametres del vol + llista de destinacions
        GameObject scroll = DefaultControls.CreateScrollView(ur);
        Configurar(scroll, panell, "Cos");
        Estirar((RectTransform)scroll.transform, Vector2.zero, new Vector2(1, 1), new Vector2(0, 0), new Vector2(0, -ALCADA_CAPCALERA));
        ScrollRect sr = scroll.GetComponent<ScrollRect>();
        sr.horizontal = false;
        sr.scrollSensitivity = 30;
        if (sr.horizontalScrollbar != null) Object.DestroyImmediate(sr.horizontalScrollbar.gameObject);
        sr.horizontalScrollbar = null;
        if (sr.verticalScrollbar != null) Object.DestroyImmediate(sr.verticalScrollbar.gameObject);
        sr.verticalScrollbar = null;
        scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0);
        RectTransform viewport = sr.viewport;
        viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero; viewport.offsetMax = Vector2.zero;
        RectTransform contingut = sr.content;
        foreach (Transform fill in contingut) Object.DestroyImmediate(fill.gameObject);
        contingut.anchorMin = new Vector2(0, 1); contingut.anchorMax = new Vector2(1, 1); contingut.pivot = new Vector2(0.5f, 1);
        contingut.sizeDelta = Vector2.zero; contingut.anchoredPosition = Vector2.zero;
        VerticalLayoutGroup vl = contingut.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset((int)MARGE, (int)MARGE, 10, 60);
        vl.spacing = 18; vl.childControlWidth = true; vl.childControlHeight = true;
        vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        contingut.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Titol(contingut, "TitolParametres", "Paràmetres del vol");
        TMP_Dropdown dropdownModo = TMP_DefaultControls.CreateDropdown(tr).GetComponent<TMP_Dropdown>();
        Configurar(dropdownModo.gameObject, contingut, "DropdownModo");
        Alcada(dropdownModo.gameObject, ALCADA_CONTROL);
        EstilDropdown(dropdownModo);
        dropdownModo.ClearOptions();
        dropdownModo.AddOptions(new System.Collections.Generic.List<string> {
            "Predir cabina (per preu)",
            "Deduir preu (per cabina)"
        });

        TMP_Dropdown dropdown = TMP_DefaultControls.CreateDropdown(tr).GetComponent<TMP_Dropdown>();
        Configurar(dropdown.gameObject, contingut, "DropdownAerolinea");
        Alcada(dropdown.gameObject, ALCADA_CONTROL);
        EstilDropdown(dropdown);

        TMP_InputField inputTarifa = TMP_DefaultControls.CreateInputField(tr).GetComponent<TMP_InputField>();
        Configurar(inputTarifa.gameObject, contingut, "InputTarifa");
        Alcada(inputTarifa.gameObject, ALCADA_CONTROL);
        EstilInput(inputTarifa, "Tarifa base (USD)");
        inputTarifa.contentType = TMP_InputField.ContentType.DecimalNumber;

        TMP_Dropdown dropdownCabina = TMP_DefaultControls.CreateDropdown(tr).GetComponent<TMP_Dropdown>();
        Configurar(dropdownCabina.gameObject, contingut, "DropdownCabina");
        Alcada(dropdownCabina.gameObject, ALCADA_CONTROL);
        EstilDropdown(dropdownCabina);
        dropdownCabina.ClearOptions();
        dropdownCabina.AddOptions(new System.Collections.Generic.List<string> {
            "Turista (0)",
            "Cabina Premium (1)"
        });
        dropdownCabina.gameObject.SetActive(false);

        TMP_Text etiquetaMes = Text(contingut, "EtiquetaMes", "Mes: 7", FONT, TextAlignmentOptions.MidlineLeft);
        Alcada(etiquetaMes.gameObject, 60);
        Slider slider = DefaultControls.CreateSlider(ur).GetComponent<Slider>();
        Configurar(slider.gameObject, contingut, "SliderMes");
        Alcada(slider.gameObject, 70);
        slider.minValue = 1; slider.maxValue = 12; slider.wholeNumbers = true; slider.value = 7;
        RectTransform maneta = slider.handleRect;
        if (maneta != null) maneta.sizeDelta = new Vector2(60, 0);

        TMP_Text textoAerolineas = Text(contingut, "TextoAerolineas", "", 30, TextAlignmentOptions.TopLeft);
        textoAerolineas.textWrappingMode = TextWrappingModes.Normal;
        textoAerolineas.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Titol(contingut, "TitolDestins", "Destinacions (toca per veure la ruta)");
        RectTransform llista = Rect("LlistaDestins", contingut);
        VerticalLayoutGroup vll = llista.gameObject.AddComponent<VerticalLayoutGroup>();
        vll.spacing = 12; vll.childControlWidth = true; vll.childControlHeight = true;
        vll.childForceExpandWidth = true; vll.childForceExpandHeight = false;
        llista.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Button plantilla = Boto(llista, tr, "PlantillaDestino", "Ciutat (IATA)", FONT);
        plantilla.GetComponent<Image>().color = new Color(1, 1, 1, 0.12f);
        TMP_Text tp = plantilla.GetComponentInChildren<TMP_Text>();
        tp.alignment = TextAlignmentOptions.MidlineLeft; tp.margin = new Vector4(30, 0, 30, 0); tp.color = Color.white;
        Alcada(plantilla.gameObject, 100);
        plantilla.gameObject.SetActive(false);

        // 4. Referencies (camps privats [SerializeField]) i esdeveniments persistents
        SerializedObject soApi = new SerializedObject(api);
        soApi.FindProperty("globus").objectReferenceValue = globus;
        soApi.FindProperty("control").objectReferenceValue = control;
        soApi.FindProperty("panell").objectReferenceValue = arrossegable;
        soApi.FindProperty("textoInfo").objectReferenceValue = textoInfo;
        soApi.FindProperty("textoResultado").objectReferenceValue = textoResultado;
        soApi.FindProperty("textoEstat").objectReferenceValue = textoEstat;
        soApi.FindProperty("textoAerolineas").objectReferenceValue = textoAerolineas;
        soApi.FindProperty("dropdownModo").objectReferenceValue = dropdownModo;
        soApi.FindProperty("dropdownCabina").objectReferenceValue = dropdownCabina;
        soApi.FindProperty("dropdownAerolinea").objectReferenceValue = dropdown;
        soApi.FindProperty("inputTarifa").objectReferenceValue = inputTarifa;
        soApi.FindProperty("sliderMes").objectReferenceValue = slider;
        soApi.FindProperty("etiquetaMes").objectReferenceValue = etiquetaMes;
        soApi.FindProperty("inputUrl").objectReferenceValue = inputUrl;
        soApi.FindProperty("panellConnexio").objectReferenceValue = conn.gameObject;
        soApi.FindProperty("llistaDestins").objectReferenceValue = llista;
        soApi.FindProperty("plantillaDestino").objectReferenceValue = plantilla;
        soApi.ApplyModifiedPropertiesWithoutUndo();

        UnityEventTools.AddPersistentListener(bPredir.onClick, api.Predir);
        UnityEventTools.AddPersistentListener(bRegistrar.onClick, api.Registrar);
        UnityEventTools.AddPersistentListener(bHistorial.onClick, api.VeureHistorial);
        UnityEventTools.AddPersistentListener(bConnectar.onClick, api.Connectar);
        UnityEventTools.AddPersistentListener(bConfig.onClick, api.AlternarConnexio);
        UnityEventTools.AddPersistentListener(inputUrl.onSubmit, api.CanviarUrl);
        UnityEventTools.AddPersistentListener(slider.onValueChanged, api.CanviarMes);
        UnityEventTools.AddPersistentListener(dropdownModo.onValueChanged, api.CanviarModo);

        // 5. Android: l'API local es http (sense HTTPS)
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

        // 5b. Realitat augmentada amb Vuforia (nomes a l'escena AR)
        if (ar) MuntarVuforia(globusGo.transform, cam.gameObject);

        // 6. Guardar escena i afegir-la al Build (la AR primera: es la que es vol al mobil)
        string path = ar ? ESCENA_AR : ESCENA;
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        bool teAr = File.Exists(ESCENA_AR), teNormal = File.Exists(ESCENA);
        var llistaEscenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        if (teAr) llistaEscenes.Add(new EditorBuildSettingsScene(ESCENA_AR, true));
        if (teNormal) llistaEscenes.Add(new EditorBuildSettingsScene(ESCENA, true));
        EditorBuildSettings.scenes = llistaEscenes.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("RAIA: escena creada a " + path);
    }

    // ---------- Vuforia (SDK 11.4.4): fa el mateix que els menus GameObject > Vuforia Engine ----------
    static void MuntarVuforia(Transform globus, GameObject cameraNormal)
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

        // El globus sura sobre el target (pla XZ, normal +Y): diametre = 0.9 x amplada del target.
        // GlobusControl el fa mirar sempre cap a la camera i permet fer zoom fins a x3.
        globus.SetParent(target.transform, false);
        globus.localPosition = new Vector3(0, 0.6f * AMPLADA_TARGET, 0);
        globus.localRotation = Quaternion.identity;
        globus.localScale = Vector3.one * (0.45f * AMPLADA_TARGET);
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

    // Les dues escenes d'un cop
    public static void CrearTotesBatch()
    {
        Crear();
        CrearAR();
        EditorApplication.Exit(0);
    }

    // ---------- ajudes: assets ----------
    static Sprite Skin(string nom) { return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/" + nom); }

    static Material MaterialUnlit(string nom, Color color)
    {
        string path = CARPETA_MATERIALS + "/" + nom + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = color;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material MaterialTerra()
    {
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(TEXTURA_TERRA);
        if (ti == null) throw new System.Exception("Falta la textura de la Terra: " + TEXTURA_TERRA);
        ti.wrapModeU = TextureWrapMode.Repeat;
        ti.wrapModeV = TextureWrapMode.Clamp;
        ti.mipmapEnabled = true;
        ti.maxTextureSize = 2048;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.SaveAndReimport();
        Material m = MaterialUnlit("Terra", Color.white);
        m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(TEXTURA_TERRA);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject GuardarPrefab(GameObject go, string nom)
    {
        string path = CARPETA_PREFABS + "/" + nom + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // Marcadors sense collider: la seleccio es fa per distancia en pantalla (GlobusControl)
    static GameObject CrearEsferaPrefab(string nom, Color color, bool esDestino)
    {
        GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        s.name = nom;
        Object.DestroyImmediate(s.GetComponent<SphereCollider>());
        s.GetComponent<MeshRenderer>().sharedMaterial = MaterialUnlit(nom, color);
        if (esDestino) s.AddComponent<DestinoScript>();
        return GuardarPrefab(s, nom);
    }

    // ---------- ajudes: UI ----------
    static RectTransform Rect(string nom, Transform pare)
    {
        GameObject go = new GameObject(nom, typeof(RectTransform));
        go.transform.SetParent(pare, false);
        return (RectTransform)go.transform;
    }

    static RectTransform Panell(string nom, Transform pare, Color color)
    {
        RectTransform rt = Rect(nom, pare);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = Skin("UISprite.psd");
        img.type = Image.Type.Sliced;
        img.color = color;
        return rt;
    }

    static void Estirar(RectTransform rt, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = min; rt.anchorMax = max;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = offsetMin; rt.offsetMax = offsetMax;
    }

    static void Configurar(GameObject go, Transform pare, string nom)
    {
        go.name = nom;
        go.transform.SetParent(pare, false);
    }

    static void Alcada(GameObject go, float alcada)
    {
        LayoutElement le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();   // ?? no serveix amb objectes de Unity (fals null)
        le.minHeight = alcada; le.preferredHeight = alcada;
    }

    static TMP_Text Text(Transform pare, string nom, string text, float mida, TextAlignmentOptions alin)
    {
        GameObject go = new GameObject(nom, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(pare, false);
        TMP_Text t = go.GetComponent<TMP_Text>();
        t.text = text; t.fontSize = mida; t.alignment = alin; t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    static void Titol(Transform pare, string nom, string text)
    {
        TMP_Text t = Text(pare, nom, text, 36, TextAlignmentOptions.BottomLeft);
        t.color = new Color(0.65f, 0.75f, 0.95f);
        t.fontStyle = FontStyles.Bold;
        Alcada(t.gameObject, 70);
    }

    static Button Boto(Transform pare, TMP_DefaultControls.Resources r, string nom, string text, float mida)
    {
        GameObject go = TMP_DefaultControls.CreateButton(r);
        Configurar(go, pare, nom);
        go.GetComponent<Image>().color = ColorBoto;
        TMP_Text t = go.GetComponentInChildren<TMP_Text>();
        t.text = text; t.fontSize = mida; t.color = Color.white;
        t.enableAutoSizing = true; t.fontSizeMin = 22; t.fontSizeMax = mida;
        return go.GetComponent<Button>();
    }

    static void EstilInput(TMP_InputField input, string placeholder)
    {
        input.textComponent.fontSize = FONT;
        TMP_Text ph = input.placeholder.GetComponent<TMP_Text>();
        ph.text = placeholder; ph.fontSize = FONT;
        input.text = "";
        // l'area de text ocupa tot el camp amb marge
        RectTransform area = (RectTransform)input.textViewport;
        if (area != null) { area.offsetMin = new Vector2(24, 8); area.offsetMax = new Vector2(-24, -8); }
    }

    static void EstilDropdown(TMP_Dropdown d)
    {
        d.captionText.fontSize = FONT;
        d.itemText.fontSize = FONT;
        RectTransform caption = d.captionText.rectTransform;
        caption.offsetMin = new Vector2(24, caption.offsetMin.y);
        RectTransform plantilla = d.template;
        plantilla.sizeDelta = new Vector2(plantilla.sizeDelta.x, 600);
        Toggle item = plantilla.GetComponentInChildren<Toggle>(true);
        if (item != null)
        {
            RectTransform it = (RectTransform)item.transform;
            it.sizeDelta = new Vector2(it.sizeDelta.x, ALCADA_CONTROL);
            RectTransform contingut = (RectTransform)it.parent;
            contingut.sizeDelta = new Vector2(contingut.sizeDelta.x, ALCADA_CONTROL + 8);
        }
        RectTransform fletxa = d.transform.Find("Arrow") as RectTransform;
        if (fletxa != null) { fletxa.sizeDelta = new Vector2(50, 50); fletxa.anchoredPosition = new Vector2(-40, 0); }
    }
}
