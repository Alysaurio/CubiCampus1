using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuManager : MonoBehaviour
{
    [Header("Referencias UI")]
    public Button btnJugar;
    public Button btnNuevaPartida;
    public Button btnMarcadores;
    public Button btnOpciones;
    public Button btnSalir;
    public Text txtProgreso;

    [Header("Nombre del jugador")]
    public NameInputField campoNombre;

    [Header("Panel Marcadores")]
    public GameObject panelMarcadores;
    public Text txtTituloMarcadores;
    public Text txtSubtituloMarcadores;
    public RectTransform listaMarcadores;
    public Text txtVacioMarcadores;
    public Text txtTuPuesto;
    public Button[] botonesDia;
    public Button btnCerrarMarcadores;

    [Header("Panel Opciones")]
    public GameObject panelOpciones;
    public Toggle toggleFullscreen;
    public Slider sliderVolumen;
    public Slider sliderIluminacion;
    public Toggle toggleTutorial;
    public Button btnCerrarOpciones;

    [Header("Configuracion")]
    public string sceneJuego = "GameScene";
    public string sceneCarga = "LoadingScene";

    static readonly Color ColOro      = new Color(1f, 0.84f, 0.35f, 1f);
    static readonly Color ColPlata    = new Color(0.82f, 0.86f, 0.94f, 1f);
    static readonly Color ColBronce   = new Color(0.88f, 0.58f, 0.31f, 1f);
    static readonly Color ColVerde    = new Color(0.35f, 0.90f, 0.45f, 1f);
    static readonly Color ColTexto    = new Color(0.95f, 0.95f, 0.98f, 1f);
    static readonly Color ColTenue    = new Color(0.72f, 0.74f, 0.82f, 1f);
    static readonly Color ColTabNormal = new Color(0.15f, 0.19f, 0.29f, 1f);
    static readonly Color ColTabTexto  = new Color(0.08f, 0.09f, 0.13f, 1f);
    static readonly Color ColFondoOro  = new Color(1f, 0.84f, 0.35f, 0.22f);
    static readonly Color ColFondoPlata = new Color(0.82f, 0.86f, 0.94f, 0.18f);
    static readonly Color ColFondoBronce = new Color(0.88f, 0.58f, 0.31f, 0.20f);
    static readonly Color ColFondoVerde = new Color(0.35f, 0.90f, 0.45f, 0.13f);
    static readonly Color ColTransparente = new Color(0f, 0f, 0f, 0f);

    class FilaMarcador
    {
        public GameObject go;
        public Image fondo;
        public Image acento;
        public Text puesto;
        public Text nombre;
        public Text puntos;
        public Text eficiencia;
        public GameObject[] brillos;
    }

    readonly List<FilaMarcador> filas = new List<FilaMarcador>();
    int diaSeleccionado = 1;
    bool filasCreadas;
    float proximoPreviewVolumen;
    Text txtIluminacion;

    void Awake()
    {
        ResolverReferencias();

        AudioManager.Ensure();
        AudioManager.SetMusicLevel(0.9f);
        AudioManager.SetMusicDuck(false);

        if (panelMarcadores != null) panelMarcadores.SetActive(false);
        if (panelOpciones != null) panelOpciones.SetActive(false);

        if (btnJugar != null) btnJugar.onClick.AddListener(OnJugarClick);
        if (btnNuevaPartida != null) btnNuevaPartida.onClick.AddListener(OnNuevaPartidaClick);
        if (btnMarcadores != null) btnMarcadores.onClick.AddListener(OnMarcadoresClick);
        if (btnOpciones != null) btnOpciones.onClick.AddListener(OnOpcionesClick);
        if (btnSalir != null) btnSalir.onClick.AddListener(OnSalirClick);

        if (btnCerrarMarcadores != null) btnCerrarMarcadores.onClick.AddListener(CerrarPaneles);
        if (btnCerrarOpciones != null) btnCerrarOpciones.onClick.AddListener(CerrarPaneles);

        if (toggleFullscreen != null)
        {
            toggleFullscreen.isOn = Screen.fullScreen;
            toggleFullscreen.onValueChanged.AddListener(val => {
                Screen.fullScreen = val;
                PlayerPrefs.SetInt("Fullscreen", val ? 1 : 0);
                PlayerPrefs.Save();
            });
        }

        if (toggleTutorial != null)
        {
            toggleTutorial.isOn = PlayerPrefs.GetInt("MostrarTutorial", 1) == 1;
            toggleTutorial.onValueChanged.RemoveAllListeners();
            toggleTutorial.onValueChanged.AddListener(CambiarTutorial);
        }

        if (sliderVolumen != null)
        {
            sliderVolumen.value = PlayerPrefs.GetFloat("Volumen", 0.8f);
            sliderVolumen.onValueChanged.AddListener(SetVolumen);
        }

        AudioManager.SetMasterVolume(PlayerPrefs.GetFloat("Volumen", 0.8f));
    }

    void Start()
    {
        ActualizarProgreso();
        PrepararMarcadores();
        AsegurarToggleTutorial();
        AsegurarControlIluminacion();
    }

    void AsegurarControlIluminacion()
    {
        if (panelOpciones == null) return;

        Transform contenedor = panelOpciones.transform.Find("ContenedorOpciones");
        if (contenedor == null) contenedor = panelOpciones.transform;

        // Reorganizar verticalmente los controles de Opciones para que encaje Iluminación con claridad
        Transform tFull = contenedor.Find("ToggleFullscreen");
        if (tFull != null)
        {
            RectTransform rt = tFull.GetComponent<RectTransform>();
            if (rt != null) rt.anchoredPosition = new Vector2(0f, 130f);
        }

        Transform tLblVol = contenedor.Find("LabelVolumen");
        if (tLblVol != null)
        {
            RectTransform rt = tLblVol.GetComponent<RectTransform>();
            if (rt != null) rt.anchoredPosition = new Vector2(-270f, 45f);
        }

        Transform tSlVol = contenedor.Find("SliderVolumen");
        if (tSlVol != null)
        {
            RectTransform rt = tSlVol.GetComponent<RectTransform>();
            if (rt != null) rt.anchoredPosition = new Vector2(110f, 45f);
        }

        if (toggleTutorial != null)
        {
            toggleTutorial.transform.SetParent(contenedor, false);
            RectTransform rtTut = toggleTutorial.GetComponent<RectTransform>();
            if (rtTut != null) rtTut.anchoredPosition = new Vector2(0f, -125f);
        }

        if (sliderIluminacion == null)
        {
            Transform existente = contenedor.Find("SliderIluminacion");
            if (existente != null) sliderIluminacion = existente.GetComponent<Slider>();
        }

        if (sliderIluminacion == null)
        {
            sliderIluminacion = SettingsManager.CreateBrightnessSlider(
                contenedor,
                ObtenerFuente(),
                new Vector2(110f, -38f),
                new Vector2(500f, 44f),
                new Vector2(-270f, -38f),
                new Vector2(240f, 60f),
                TextAnchor.MiddleRight,
                22,
                out txtIluminacion
            );
        }
        else
        {
            float val = SettingsManager.GetBrightness();
            sliderIluminacion.SetValueWithoutNotify(val);
            sliderIluminacion.onValueChanged.RemoveAllListeners();
            sliderIluminacion.onValueChanged.AddListener(v =>
            {
                SettingsManager.SetBrightness(v, true);
                if (txtIluminacion != null) txtIluminacion.text = SettingsManager.FormatBrightnessText(v);
            });
        }
    }

    void AsegurarToggleTutorial()
    {
        if (toggleTutorial != null) return;
        if (panelOpciones == null) return;
        GameObject go = new GameObject("ToggleTutorial");
        go.transform.SetParent(panelOpciones.transform, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(200, 30);
        rt.anchoredPosition = new Vector2(0, -95);
        Toggle t = go.AddComponent<Toggle>();
        toggleTutorial = t;
        GameObject bg = new GameObject("Background");
        bg.transform.SetParent(go.transform, false);
        RectTransform rtb = bg.AddComponent<RectTransform>();
        rtb.sizeDelta = new Vector2(24, 24);
        rtb.anchoredPosition = new Vector2(-80, 0);
        Image ibg = bg.AddComponent<Image>();
        ibg.color = Color.white;
        GameObject check = new GameObject("Checkmark");
        check.transform.SetParent(bg.transform, false);
        RectTransform rtc = check.AddComponent<RectTransform>();
        rtc.sizeDelta = new Vector2(16, 16);
        Image ic = check.AddComponent<Image>();
        ic.color = Color.black;
        t.graphic = ic;
        t.targetGraphic = ibg;
        GameObject lbl = new GameObject("Label");
        lbl.transform.SetParent(go.transform, false);
        RectTransform rtl = lbl.AddComponent<RectTransform>();
        rtl.sizeDelta = new Vector2(150, 30);
        rtl.anchoredPosition = new Vector2(20, 0);
        Text tx = lbl.AddComponent<Text>();
        tx.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tx.fontSize = 18;
        tx.color = Color.white;
        tx.alignment = TextAnchor.MiddleLeft;
        tx.text = "TUTORIAL";
        t.isOn = PlayerPrefs.GetInt("MostrarTutorial", 1) == 1;
        t.onValueChanged.RemoveAllListeners();
        t.onValueChanged.AddListener(CambiarTutorial);
    }

    public void CambiarTutorial(bool activar)
    {
        AudioManager.Play(Sfx.UiClick, 0.7f, activar ? 1.15f : 0.9f);
        PlayerPrefs.SetInt("MostrarTutorial", activar ? 1 : 0);
        PlayerPrefs.Save();
    }

    void ActualizarProgreso()
    {
        int dia = DayProgression.DiaGuardado();

        if (btnJugar != null)
        {
            Text etiqueta = btnJugar.GetComponentInChildren<Text>();
            if (etiqueta != null)
                etiqueta.text = dia > 1 ? "CONTINUAR  -  DÍA " + dia : "JUGAR  -  DÍA 1";
        }

        if (txtProgreso != null)
            txtProgreso.text = "CAMPAÑA  -  DÍA " + dia + " / " + DayProgression.TotalDias +
                               "   |   META " + Mathf.RoundToInt(DayProgression.Get(dia).umbralEficiencia) + "%";
    }

    void ResolverReferencias()
    {
        if (btnJugar == null) btnJugar = BuscarBoton("BtnJugar");
        if (btnNuevaPartida == null) btnNuevaPartida = BuscarBoton("BtnNuevaPartida");
        if (btnMarcadores == null) btnMarcadores = BuscarBoton("BtnMarcadores");
        if (btnOpciones == null) btnOpciones = BuscarBoton("BtnOpciones");
        if (btnSalir == null) btnSalir = BuscarBoton("BtnSalir");

        if (btnCerrarMarcadores == null) btnCerrarMarcadores = BuscarBoton("BtnCerrarMarcadores");
        if (btnCerrarOpciones == null) btnCerrarOpciones = BuscarBoton("BtnCerrarOpciones");

        if (panelMarcadores == null) panelMarcadores = BuscarGO("PanelMarcadores");
        if (panelOpciones == null) panelOpciones = BuscarGO("PanelOpciones");

        if (txtProgreso == null)
        {
            GameObject progresoGO = BuscarGO("TxtProgreso");
            if (progresoGO != null) txtProgreso = progresoGO.GetComponent<Text>();
        }

        if (campoNombre == null)
        {
            GameObject nombreGO = BuscarGO("NombreInput");
            if (nombreGO != null) campoNombre = nombreGO.GetComponent<NameInputField>();
        }

        if (txtTituloMarcadores == null)
        {
            GameObject go = BuscarGO("TituloMarcadores");
            if (go != null) txtTituloMarcadores = go.GetComponent<Text>();
        }

        if (txtSubtituloMarcadores == null)
        {
            GameObject go = BuscarGO("SubTituloMarcadores");
            if (go != null) txtSubtituloMarcadores = go.GetComponent<Text>();
        }

        if (listaMarcadores == null)
        {
            GameObject go = BuscarGO("ListaMarcadores");
            if (go != null) listaMarcadores = go.GetComponent<RectTransform>();
        }

        if (txtVacioMarcadores == null)
        {
            GameObject go = BuscarGO("TxtVacioMarcadores");
            if (go != null) txtVacioMarcadores = go.GetComponent<Text>();
        }

        if (txtTuPuesto == null)
        {
            GameObject go = BuscarGO("TxtTuPuesto");
            if (go != null) txtTuPuesto = go.GetComponent<Text>();
        }

        if (botonesDia == null || botonesDia.Length == 0)
        {
            botonesDia = new Button[DayProgression.TotalDias];
            for (int i = 0; i < botonesDia.Length; i++)
                botonesDia[i] = BuscarBoton("BtnDia" + (i + 1));
        }

        if (toggleTutorial == null)
        {
            GameObject tutGO = BuscarGO("ToggleTutorial");
            if (tutGO != null) toggleTutorial = tutGO.GetComponent<Toggle>();
        }

        if (sliderVolumen == null)
        {
            GameObject sliderGO = BuscarGO("SliderVolumen");
            if (sliderGO != null) sliderVolumen = sliderGO.GetComponent<Slider>();
        }
    }

    static GameObject BuscarGO(string nombre)
    {
        GameObject[] todos = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < todos.Length; i++)
        {
            if (todos[i] != null && todos[i].scene.IsValid() && todos[i].name == nombre)
                return todos[i];
        }
        return GameObject.Find(nombre);
    }

    static Button BuscarBoton(string nombre)
    {
        GameObject go = BuscarGO(nombre);
        return go != null ? go.GetComponent<Button>() : null;
    }

    // ------------------------------------------------------------------ marcadores

    void PrepararMarcadores()
    {
        if (listaMarcadores == null) return;

        if (!filasCreadas)
        {
            CrearFilas();
            filasCreadas = true;
        }

        ConfigurarBotonesDia();

        diaSeleccionado = Mathf.Clamp(DayProgression.DiaGuardado(), 1, DayProgression.TotalDias);
        ActualizarColoresTabs();
        RefrescarMarcadores();
    }

    void ConfigurarBotonesDia()
    {
        if (botonesDia == null) return;

        for (int i = 0; i < botonesDia.Length; i++)
        {
            if (botonesDia[i] == null) continue;

            int dia = i + 1;
            botonesDia[i].onClick.RemoveAllListeners();
            botonesDia[i].onClick.AddListener(delegate
            {
                AudioManager.Play(Sfx.UiClick, 0.65f, 1.12f);
                SeleccionarDia(dia);
            });
        }
    }

    void CrearFilas()
    {
        Font fuente = ObtenerFuente();

        for (int i = 0; i < LeaderboardStore.MaxEntradas; i++)
            filas.Add(CrearFila(i, fuente));
    }

    Font ObtenerFuente()
    {
        if (txtVacioMarcadores != null && txtVacioMarcadores.font != null) return txtVacioMarcadores.font;
        if (txtTuPuesto != null && txtTuPuesto.font != null) return txtTuPuesto.font;
        if (txtTituloMarcadores != null && txtTituloMarcadores.font != null) return txtTituloMarcadores.font;
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    FilaMarcador CrearFila(int indice, Font fuente)
    {
        FilaMarcador fila = new FilaMarcador();

        GameObject go = new GameObject("Fila" + (indice + 1), typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(listaMarcadores, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        Posicionar(rt, new Vector2(0f, 300f - 14.5f - indice * 29f), new Vector2(1440f, 29f));

        fila.go = go;
        fila.fondo = go.AddComponent<Image>();
        fila.fondo.color = ColTransparente;
        fila.fondo.raycastTarget = false;

        GameObject acentoGO = new GameObject("Acento", typeof(RectTransform));
        acentoGO.layer = 5;
        acentoGO.transform.SetParent(go.transform, false);
        Posicionar(acentoGO.GetComponent<RectTransform>(), new Vector2(-706f, 0f), new Vector2(5f, 19f));
        fila.acento = acentoGO.AddComponent<Image>();
        fila.acento.color = ColTransparente;
        fila.acento.raycastTarget = false;

        fila.puesto = CrearTexto(go.transform, "Puesto", fuente, 21, TextAnchor.MiddleCenter, ColTenue);
        Posicionar(fila.puesto.rectTransform, new Vector2(-672f, 0f), new Vector2(70f, 29f));
        fila.puesto.fontStyle = FontStyle.Bold;

        fila.nombre = CrearTexto(go.transform, "Nombre", fuente, 22, TextAnchor.MiddleLeft, ColTexto);
        Posicionar(fila.nombre.rectTransform, new Vector2(-305f, 0f), new Vector2(660f, 29f));

        fila.puntos = CrearTexto(go.transform, "Puntos", fuente, 22, TextAnchor.MiddleRight, ColTexto);
        Posicionar(fila.puntos.rectTransform, new Vector2(330f, 0f), new Vector2(260f, 29f));

        fila.eficiencia = CrearTexto(go.transform, "Eficiencia", fuente, 21, TextAnchor.MiddleRight, ColTexto);
        Posicionar(fila.eficiencia.rectTransform, new Vector2(630f, 0f), new Vector2(170f, 29f));

        if (indice < 3)
            fila.brillos = CrearBrillos(go.transform, indice);

        return fila;
    }

    GameObject[] CrearBrillos(Transform padre, int indiceFila)
    {
        Color color = indiceFila == 0 ? ColOro : (indiceFila == 1 ? ColPlata : ColBronce);
        GameObject[] brillos = new GameObject[4];
        Vector2[] posiciones =
        {
            new Vector2(-712f, 7f),
            new Vector2(-712f, -8f),
            new Vector2(712f, 7f),
            new Vector2(712f, -8f)
        };
        float[] tamanos = { 9f, 6f, 8f, 6f };

        for (int i = 0; i < brillos.Length; i++)
        {
            GameObject go = new GameObject("Brillo" + i, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(padre, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            Posicionar(rt, posiciones[i], new Vector2(tamanos[i], tamanos[i]));
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);

            Image img = go.AddComponent<Image>();
            img.color = new Color(color.r, color.g, color.b, 1f);
            img.raycastTarget = false;

            UISparkle brillo = go.AddComponent<UISparkle>();
            brillo.Configurar(indiceFila * 1.9f + i * 1.3f);

            brillos[i] = go;
        }

        return brillos;
    }

    static Text CrearTexto(Transform padre, string nombre, Font fuente, int tamano, TextAnchor anclaje, Color color)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(padre, false);

        Text t = go.AddComponent<Text>();
        t.font = fuente;
        t.fontSize = tamano;
        t.alignment = anclaje;
        t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static void Posicionar(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one;
    }

    void ActualizarColoresTabs()
    {
        if (botonesDia == null) return;

        for (int i = 0; i < botonesDia.Length; i++)
        {
            if (botonesDia[i] == null) continue;

            bool seleccionado = (i + 1) == diaSeleccionado;
            Image fondo = botonesDia[i].GetComponent<Image>();
            if (fondo != null) fondo.color = seleccionado ? ColOro : ColTabNormal;

            Text etiqueta = botonesDia[i].GetComponentInChildren<Text>();
            if (etiqueta != null) etiqueta.color = seleccionado ? ColTabTexto : ColTenue;
        }
    }

    public void SeleccionarDia(int dia)
    {
        diaSeleccionado = Mathf.Clamp(dia, 1, DayProgression.TotalDias);
        ActualizarColoresTabs();
        RefrescarMarcadores();
    }

    void RefrescarMarcadores()
    {
        if (txtTituloMarcadores != null) txtTituloMarcadores.text = "MARCADORES";

        if (txtSubtituloMarcadores != null)
        {
            float meta = DayProgression.Get(diaSeleccionado).umbralEficiencia;
            txtSubtituloMarcadores.text = "DÍA " + diaSeleccionado + " / " + DayProgression.TotalDias +
                                          "   -   META " + Mathf.RoundToInt(meta) + "%" +
                                          "   -   TOP " + LeaderboardStore.MaxEntradas;
        }

        List<LeaderboardEntry> entradas = LeaderboardStore.Top(diaSeleccionado, LeaderboardStore.MaxEntradas);
        string jugador = LeaderboardStore.NombreJugador();

        for (int i = 0; i < filas.Count; i++)
        {
            if (i < entradas.Count) MostrarFila(filas[i], i + 1, entradas[i], jugador);
            else filas[i].go.SetActive(false);
        }

        if (txtVacioMarcadores != null)
        {
            txtVacioMarcadores.gameObject.SetActive(entradas.Count == 0);
            txtVacioMarcadores.text = "AÚN NO HAY MARCAS EN EL DÍA " + diaSeleccionado +
                                      "\nSÉ EL PRIMERO EN ENTRAR AL TOP";
        }

        if (txtTuPuesto != null)
        {
            int mejor = LeaderboardStore.MejorPuesto(diaSeleccionado, jugador);

            if (mejor > 0)
            {
                txtTuPuesto.text = jugador + "   -   TU MEJOR PUESTO EN ESTE DÍA: #" + mejor;
                txtTuPuesto.color = ColorDePuesto(mejor, true);
            }
            else
            {
                txtTuPuesto.text = jugador + "   -   SIN MARCA EN ESTE DÍA";
                txtTuPuesto.color = ColTenue;
            }
        }
    }

    void MostrarFila(FilaMarcador fila, int puesto, LeaderboardEntry entrada, string jugador)
    {
        fila.go.SetActive(true);

        bool esJugador = string.Equals(entrada.nombre, jugador, StringComparison.OrdinalIgnoreCase);
        Color acento = ColorDePuesto(puesto, false);

        fila.fondo.color = puesto == 1 ? ColFondoOro
                         : puesto == 2 ? ColFondoPlata
                         : puesto == 3 ? ColFondoBronce
                         : puesto <= 10 ? ColFondoVerde
                         : ColTransparente;

        fila.acento.color = puesto <= 10 ? acento : ColTransparente;

        fila.puesto.text = puesto.ToString();
        fila.puesto.color = puesto <= 10 ? acento : ColTenue;
        fila.puesto.fontStyle = puesto <= 3 ? FontStyle.Bold : FontStyle.Normal;

        fila.nombre.text = entrada.nombre + (esJugador ? "   -   TÚ" : "");
        fila.nombre.color = esJugador ? Color.white : (puesto <= 3 ? acento : (puesto <= 10 ? new Color(0.84f, 0.97f, 0.87f) : ColTenue));

        fila.puntos.text = entrada.score + " pts";
        fila.puntos.color = fila.nombre.color;

        fila.eficiencia.text = Mathf.RoundToInt(entrada.eficiencia) + "%";
        fila.eficiencia.color = puesto <= 10 ? acento : ColTenue;

        if (fila.brillos != null)
        {
            bool visibles = puesto <= 3;
            for (int i = 0; i < fila.brillos.Length; i++)
                fila.brillos[i].SetActive(visibles);
        }
    }

    static Color ColorDePuesto(int puesto, bool paraTexto)
    {
        if (puesto == 1) return ColOro;
        if (puesto == 2) return ColPlata;
        if (puesto == 3) return ColBronce;
        if (puesto <= 10) return ColVerde;
        return paraTexto ? ColTenue : ColTransparente;
    }

    public void MostrarMarcadores()
    {
        if (panelMarcadores == null) return;

        if (campoNombre != null) campoNombre.SoltarFoco();

        panelMarcadores.SetActive(true);
        diaSeleccionado = Mathf.Clamp(DayProgression.DiaGuardado(), 1, DayProgression.TotalDias);
        ActualizarColoresTabs();
        RefrescarMarcadores();
    }

    // ------------------------------------------------------------------ navegacion

    void OnJugarClick()
    {
        if (campoNombre != null) campoNombre.SoltarFoco();

        AudioManager.Play(Sfx.UiClick, 0.9f, 1.05f);

        PlayerPrefs.SetString("EscenaDestino", sceneJuego);
        PlayerPrefs.Save();
        SceneManager.LoadScene(sceneCarga);
    }

    void OnMarcadoresClick()
    {
        AudioManager.Play(Sfx.UiClick, 0.8f, 1.1f);
        if (panelOpciones != null) panelOpciones.SetActive(false);
        MostrarMarcadores();
    }

    void OnOpcionesClick()
    {
        AudioManager.Play(Sfx.UiClick, 0.8f, 0.95f);
        if (campoNombre != null) campoNombre.SoltarFoco();
        if (panelMarcadores != null) panelMarcadores.SetActive(false);
        if (panelOpciones == null) return;
        bool abrir = !panelOpciones.activeSelf;
        panelOpciones.SetActive(abrir);
        if (abrir && sliderIluminacion != null)
        {
            float b = SettingsManager.GetBrightness();
            sliderIluminacion.SetValueWithoutNotify(b);
            if (txtIluminacion != null) txtIluminacion.text = SettingsManager.FormatBrightnessText(b);
        }
    }

    void OnSalirClick()
    {
        AudioManager.Play(Sfx.UiClick, 0.8f, 0.8f);
        if (campoNombre != null) campoNombre.SoltarFoco();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void CerrarPaneles()
    {
        AudioManager.Play(Sfx.UiClick, 0.8f, 0.9f);
        if (panelMarcadores != null) panelMarcadores.SetActive(false);
        if (panelOpciones != null) panelOpciones.SetActive(false);
    }

    void OnNuevaPartidaClick()
    {
        if (campoNombre != null) campoNombre.SoltarFoco();

        AudioManager.Play(Sfx.UiClick, 0.9f, 1.05f);

        // Reiniciar progreso de la campana al dia 1.
        DayProgression.Reiniciar();

        // Volver a habilitar el tutorial para que se muestre en el nuevo dia 1.
        PlayerPrefs.SetInt(TutorialDia1.PrefKey, 0);
        PlayerPrefs.SetInt("MostrarTutorial", 1);
        PlayerPrefs.Save();

        // Cargar el juego desde el dia 1.
        PlayerPrefs.SetString("EscenaDestino", sceneJuego);
        PlayerPrefs.Save();
        SceneManager.LoadScene(sceneCarga);
    }

    public void SetVolumen(float value)
    {
        AudioManager.SetMasterVolume(value);
        PlayerPrefs.SetFloat("Volumen", value);

        // El slider apenas tiene sonido propio: un blip corto para oir el cambio.
        if (Time.unscaledTime >= proximoPreviewVolumen && value > 0.01f)
        {
            proximoPreviewVolumen = Time.unscaledTime + 0.16f;
            AudioManager.Play(Sfx.Tick, 0.85f, 1.4f);
        }
    }
}
