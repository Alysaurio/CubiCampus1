using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum SeatKind
{
    Simple,   // cubículo de silencio, 1 persona
    Doble,    // mesa doble flexible, 2 personas
    Ruido     // zona de ruido, solo grupos
}

/// <summary>
/// Un puesto de la sala. Controla ocupacion, suciedad, Apartados y contaminacion.
/// Toda la parte visual son cuadrados geometricos (SpriteRenderer).
/// </summary>
public class Seat : MonoBehaviour
{
    [Header("Configuracion")]
    public int seatId;
    public SeatKind kind = SeatKind.Simple;
    public int capacity = 1;
    public bool hasOutlet;
    public Vector2 size = new Vector2(1.6f, 1.0f);

    [Header("Estado")]
    public List<Student> occupants = new List<Student>();
    public bool blocked;
    [Range(0f, 1f)] public float dirtAmount;   // 0 = limpia, 1 = mancha completa
    public bool pairBonus;
    public float contaminatedUntil;

    [Header("Pelea de carreras")]
    public bool fightActive;
    public float fightTimer;
    public float fightStartTime;

    [Header("Grupo exclusivo de carrera")]
    public bool exclusive;
    public Career exclusiveCareer;
    public Transform groupRoot;
    public TextMesh groupLabel;
    public SpriteRenderer groupBand;

    [Header("Limpieza")]
    [Tooltip("Distancia total de arrastre (unidades de mundo) para quitar una mancha completa.")]
    public float scrubDistance = 2.2f;
    [Tooltip("Sprites de basura (trash1 a trash10) que aparecen aleatoriamente sobre la mesa sucia.")]
    public Sprite[] trashSprites;

    [Header("Visual (asignado por el builder)")]
    public SpriteRenderer fill;
    public SpriteRenderer border;
    public SpriteRenderer outletIcon;
    public Transform blockerRoot;
    public Transform dirtRoot;

    static Sprite[] cachedTrashSprites;
    const float TrashTargetWorldSize = 0.48f;

    float blockedTime;
    bool contaminatedNeighbor;
    bool cleaning;
    float cleaningLeft;
    int highlight;

    void Awake()
    {
        EnsureTrashSprites();
        if (dirtRoot == null) dirtRoot = transform.Find("Suciedad");
        ApplyTrashVisuals();
    }

    public void EnsureTrashSprites()
    {
        if (HasValidSprites(trashSprites)) return;

        if (!HasValidSprites(cachedTrashSprites))
        {
            List<Sprite> loaded = new List<Sprite>();
            for (int i = 1; i <= 10; i++)
            {
                Sprite s = Resources.Load<Sprite>("Trashes/trash" + i);
                if (s == null)
                {
                    Sprite[] allRes = Resources.LoadAll<Sprite>("Trashes/trash" + i);
                    if (allRes != null && allRes.Length > 0) s = allRes[0];
                }
#if UNITY_EDITOR
                if (s == null)
                {
                    Object[] objs = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/trashes/trash" + i + ".png");
                    if (objs != null)
                    {
                        for (int k = 0; k < objs.Length; k++)
                        {
                            if (objs[k] is Sprite sp)
                            {
                                s = sp;
                                break;
                            }
                        }
                    }
                }
#endif
                if (s != null) loaded.Add(s);
            }
            if (loaded.Count > 0) cachedTrashSprites = loaded.ToArray();
        }

        if (HasValidSprites(cachedTrashSprites))
            trashSprites = cachedTrashSprites;
    }

    static bool HasValidSprites(Sprite[] arr)
    {
        if (arr == null || arr.Length == 0) return false;
        for (int i = 0; i < arr.Length; i++)
        {
            if (arr[i] != null) return true;
        }
        return false;
    }

    Sprite PickRandomTrashSprite()
    {
        EnsureTrashSprites();
        if (!HasValidSprites(trashSprites)) return null;

        for (int tries = 0; tries < 5; tries++)
        {
            Sprite candidate = trashSprites[Random.Range(0, trashSprites.Length)];
            if (candidate != null) return candidate;
        }
        for (int i = 0; i < trashSprites.Length; i++)
        {
            if (trashSprites[i] != null) return trashSprites[i];
        }
        return null;
    }

    void ApplyTrashSpriteToRenderer(SpriteRenderer sr)
    {
        if (sr == null) return;
        Sprite sp = PickRandomTrashSprite();
        if (sp == null) return;

        sr.sprite = sp;
        sr.color = Color.white;
        sr.sortingLayerName = "Default";
        sr.sortingOrder = 9;

        Vector3 bSize = sp.bounds.size;
        float maxDim = Mathf.Max(0.01f, Mathf.Max(bSize.x, bSize.y));
        float scale = TrashTargetWorldSize / maxDim;
        Vector3 finalScale = new Vector3(scale, scale, 1f);
        sr.transform.localScale = finalScale;

        TrashVisualPulse pulse = sr.GetComponent<TrashVisualPulse>();
        if (pulse == null) pulse = sr.gameObject.AddComponent<TrashVisualPulse>();
        pulse.SetBaseTransform(finalScale, sr.transform.localEulerAngles.z);
    }

    public void ApplyTrashVisuals()
    {
        EnsureTrashSprites();
        if (dirtRoot == null) dirtRoot = transform.Find("Suciedad");
        if (dirtRoot == null) return;

        for (int i = 0; i < dirtRoot.childCount; i++)
        {
            SpriteRenderer sr = dirtRoot.GetChild(i).GetComponent<SpriteRenderer>();
            if (sr != null) ApplyTrashSpriteToRenderer(sr);
        }
    }

    public bool dirty { get { return dirtAmount > 0.001f; } }

    public float DirtAmount { get { return dirtAmount; } }

    public bool IsCondemned
    {
        get { return Time.time < contaminatedUntil; }
    }

    public bool IsFree
    {
        get
        {
            return !blocked && !dirty && !cleaning && !IsCondemned && occupants.Count < capacity;
        }
    }

    /// <summary>
    /// Hay conflicto si la mesa es exclusiva de una carrera y alguien de otra
    /// carrera se sienta, o si dos ocupantes tienen carreras distintas.
    /// </summary>
    public bool HasCareerConflict
    {
        get
        {
            if (exclusive)
            {
                for (int i = 0; i < occupants.Count; i++)
                {
                    Student o = occupants[i];
                    if (o == null || o.profile == null) continue;
                    if (o.profile.career != exclusiveCareer) return true;
                }
            }

            if (occupants.Count < 2) return false;

            Career first = occupants[0] != null && occupants[0].profile != null
                ? occupants[0].profile.career
                : Career.MecatronicaIndustrial;

            for (int i = 1; i < occupants.Count; i++)
            {
                Student o = occupants[i];
                if (o == null || o.profile == null) continue;
                if (o.profile.career != first) return true;
            }
            return false;
        }
    }

    bool AllOccupantsSameCareer()
    {
        if (occupants.Count == 0) return true;

        Career first = occupants[0] != null && occupants[0].profile != null
            ? occupants[0].profile.career
            : Career.MecatronicaIndustrial;

        for (int i = 1; i < occupants.Count; i++)
        {
            Student o = occupants[i];
            if (o == null || o.profile == null) continue;
            if (o.profile.career != first) return false;
        }
        return true;
    }

    public bool HasReadyOccupant
    {
        get
        {
            for (int i = 0; i < occupants.Count; i++)
            {
                if (occupants[i] == null) continue;
                if (occupants[i].state == StudentState.Ready || occupants[i].state == StudentState.Packing) return true;
            }
            return false;
        }
    }

    // ------------------------------------------------------------------ visual

    [Header("Highlight")]
    public GameObject highlightRoot;
    public SpriteRenderer highlightBorder;
    bool highlightActive;
    float highlightPulse;

    public void BuildVisuals()
    {
        if (fill != null) return;

        Color cFill = BaseFill(kind);
        Color cBorder = BaseBorder(kind);

        // Borde (detras) y cuerpo
        border = PixelFactory.Quad("Borde", transform, Vector3.zero, size, cBorder, 2);
        fill = PixelFactory.Quad("Cuerpo", transform, Vector3.zero, size * 0.88f, cFill, 3);

        // Highlight para arrastre
        highlightRoot = new GameObject("HighlightDrag");
        highlightRoot.transform.SetParent(transform, false);
        highlightBorder = PixelFactory.Quad("BordeHL", highlightRoot.transform, Vector3.zero, size * 1.08f, new Color(0.3f, 1f, 0.45f), 1);
        highlightRoot.SetActive(false);

        // Enchufe (rayo) en la esquina. Se crea aqui y tambien puede activarse
        // despues desde RoomLayout con SetOutlet.
        if (hasOutlet) BuildOutletIcon();

        // Marca de zona de ruido
        if (kind == SeatKind.Ruido)
        {
            PixelFactory.Quad("Ondas1", transform,
                new Vector3(-size.x * 0.5f + 0.20f, -size.y * 0.5f + 0.16f, 0f),
                new Vector2(0.10f, 0.10f), new Color(1f, 0.75f, 0.40f, 0.85f), 5);
            PixelFactory.Quad("Ondas2", transform,
                new Vector3(-size.x * 0.5f + 0.34f, -size.y * 0.5f + 0.16f, 0f),
                new Vector2(0.08f, 0.08f), new Color(1f, 0.75f, 0.40f, 0.55f), 5);
        }

        // Mesa doble: marca los dos huecos para que se vea que caben 2 alumnos.
        if (capacity > 1)
        {
            Color slot = new Color(1f, 1f, 1f, 0.14f);
            for (int i = 0; i < capacity; i++)
            {
                PixelFactory.Quad("Hueco" + (i + 1), transform,
                    new Vector3(SpotOffsetX(i), -0.05f, 0f),
                    new Vector2(0.30f, 0.34f), slot, 4);
            }
        }

        BuildBlocker();
        BuildDirt();
        RefreshVisual();
    }

    // ------------------------------------------------------------------ enchufe

    void BuildOutletIcon()
    {
        if (outletIcon != null) return;

        // Rayo amarillo simple: cuerpo + punta.
        Color amarillo = new Color(1f, 0.86f, 0.30f);
        outletIcon = PixelFactory.Quad("Enchufe", transform,
            new Vector3(size.x * 0.5f - 0.22f, size.y * 0.5f - 0.20f, 0f),
            new Vector2(0.24f, 0.24f), amarillo, 6);

        PixelFactory.Quad("Rayo1", outletIcon.transform, new Vector3(0f, 0f, 0f),
            new Vector2(0.25f, 0.5f), new Color(0.25f, 0.22f, 0.10f), 6);
    }

    public void SetOutlet(bool value)
    {
        hasOutlet = value;
        if (value) BuildOutletIcon();
        if (outletIcon != null) outletIcon.gameObject.SetActive(value);
    }

    // ------------------------------------------------------------------ grupo de carrera

    /// <summary>
    /// Marca la mesa como parte de un pequeno grupo exclusivo de una carrera.
    /// La franja de color y la etiqueta permiten verlo de un vistazo.
    /// </summary>
    public void SetCareerGroup(bool active, Career career)
    {
        exclusive = active;
        exclusiveCareer = career;

        if (!active)
        {
            if (groupRoot != null) groupRoot.gameObject.SetActive(false);
            return;
        }

        if (groupRoot == null) BuildGroupMarker();

        groupRoot.gameObject.SetActive(true);
        Color c = StudentProfile.ColorOf(career);
        c.a = 0.75f;
        if (groupBand != null)
        {
            groupBand.color = c;
            groupBand.transform.localScale = new Vector3(1.8f, 0.3f, 1f);
        }
        if (groupLabel != null) groupLabel.fontStyle = FontStyle.Bold;
        if (groupLabel != null)
        {
            groupLabel.text = StudentProfile.ShortCode(career);
            groupLabel.color = Color.black;
        groupLabel.fontStyle = FontStyle.Bold;
        }
        RefreshVisual();
    }

    void BuildGroupMarker()
    {
        GameObject root = new GameObject("GrupoCarrera");
        root.transform.SetParent(transform, false);
        groupRoot = root.transform;

        float y = size.y * 0.5f - 0.13f;
        groupBand = PixelFactory.Quad("GrupoFranja", groupRoot,
            new Vector3(0f, y, 0f), new Vector2(1.8f, 0.3f),
            new Color(1f, 1f, 1f, 0.75f), 5);
        groupBand.transform.localScale = new Vector3(1.8f, 0.3f, 1f);

        GameObject labelGO = new GameObject("GrupoTexto");
        labelGO.transform.SetParent(groupRoot, false);
        labelGO.transform.localPosition = new Vector3(0f, y, 0f);

        groupLabel = labelGO.AddComponent<TextMesh>();
        groupLabel.anchor = TextAnchor.MiddleCenter;
        groupLabel.alignment = TextAlignment.Center;
        groupLabel.fontSize = 64;
        groupLabel.characterSize = 0.055f;
        groupLabel.color = Color.black;
        groupLabel.fontStyle = FontStyle.Bold;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font != null)
        {
            groupLabel.font = font;
            MeshRenderer mr = labelGO.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = font.material;
                mr.sortingOrder = 7;
            }
        }
    }

    void BuildBlocker()
    {
        GameObject root = new GameObject("Apartado");
        root.transform.SetParent(transform, false);
        blockerRoot = root.transform;

        PixelFactory.Quad("Mochila", blockerRoot, Vector3.zero, new Vector2(0.62f, 0.70f),
            new Color(0.40f, 0.26f, 0.14f), 9);

        SpriteRenderer x1 = PixelFactory.Quad("X1", blockerRoot, new Vector3(0f, 0f, 0f),
            new Vector2(0.80f, 0.10f), new Color(1f, 0.30f, 0.30f), 10);
        x1.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        SpriteRenderer x2 = PixelFactory.Quad("X2", blockerRoot, new Vector3(0f, 0f, 0f),
            new Vector2(0.80f, 0.10f), new Color(1f, 0.30f, 0.30f), 10);
        x2.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);

        blockerRoot.gameObject.SetActive(false);
    }

    void BuildDirt()
    {
        EnsureTrashSprites();

        GameObject root = new GameObject("Suciedad");
        root.transform.SetParent(transform, false);
        dirtRoot = root.transform;

        // Residuos (trashes) que se van quitando uno a uno mientras el jugador "raspa".
        Vector2[] posiciones = {
            new Vector2(-0.30f, 0.12f),
            new Vector2(0.02f, -0.14f),
            new Vector2(0.32f, 0.14f),
            new Vector2(-0.08f, 0.22f),
            new Vector2(0.20f, -0.20f)
        };
        float[] giros = { 14f, -9f, 22f, -18f, 8f };

        float escalaX = size.x / 1.55f;
        for (int i = 0; i < posiciones.Length; i++)
        {
            Vector3 p = new Vector3(posiciones[i].x * escalaX, posiciones[i].y, 0f);
            GameObject trashGO = new GameObject("Basura" + (i + 1));
            trashGO.transform.SetParent(dirtRoot, false);
            trashGO.transform.localPosition = p;
            trashGO.transform.localRotation = Quaternion.Euler(0f, 0f, giros[i]);

            SpriteRenderer sr = trashGO.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 9;
            if (HasValidSprites(trashSprites))
            {
                ApplyTrashSpriteToRenderer(sr);
            }
            else
            {
                sr.sprite = PixelFactory.White;
                sr.color = new Color(0.62f, 0.52f, 0.36f, 0.95f);
                trashGO.transform.localScale = new Vector3(0.26f, 0.16f, 1f);
            }
        }

        dirtRoot.gameObject.SetActive(false);
    }

    void RefreshDirt()
    {
        if (dirtRoot == null) return;

        dirtRoot.gameObject.SetActive(dirty);
        if (!dirty) return;

        // Cada mancha desaparece cuando la suciedad restante baja de su umbral.
        int total = dirtRoot.childCount;
        for (int i = 0; i < total; i++)
        {
            float umbral = (total - i) / (float)(total + 1);
            Transform blob = dirtRoot.GetChild(i);
            blob.gameObject.SetActive(dirtAmount >= umbral);
        }
    }

    static Color BaseFill(SeatKind k)
    {
        switch (k)
        {
            case SeatKind.Doble: return new Color(0.13f, 0.33f, 0.26f);
            case SeatKind.Ruido: return new Color(0.40f, 0.22f, 0.11f);
            default: return new Color(0.14f, 0.28f, 0.45f);
        }
    }

    static Color BaseBorder(SeatKind k)
    {
        switch (k)
        {
            case SeatKind.Doble: return new Color(0.30f, 0.78f, 0.54f);
            case SeatKind.Ruido: return new Color(0.95f, 0.60f, 0.28f);
            default: return new Color(0.34f, 0.60f, 0.92f);
        }
    }

    public void SetHighlight(int state)
    {
        highlight = state;
        RefreshVisual();
    }

    void RefreshVisual()
    {
        if (fill == null || border == null) return;

        Color cFill = BaseFill(kind);
        Color cBorder = BaseBorder(kind);

        if (blocked)
        {
            cFill = new Color(0.40f, 0.10f, 0.10f);
            cBorder = new Color(1f, 0.28f, 0.28f);
        }
        else if (dirty)
        {
            float t = Mathf.Clamp01(dirtAmount);
            cFill = Color.Lerp(BaseFill(kind), new Color(0.34f, 0.27f, 0.17f), t);
            cBorder = Color.Lerp(BaseBorder(kind), new Color(0.60f, 0.46f, 0.28f), t);
        }
        else if (IsCondemned)
        {
            cFill = new Color(0.30f, 0.22f, 0.10f);
            cBorder = new Color(0.85f, 0.60f, 0.20f);
        }
        else if (cleaning)
        {
            cFill = new Color(0.22f, 0.30f, 0.42f);
            cBorder = new Color(0.55f, 0.90f, 1f);
        }
        else if (fightActive)
        {
            cFill = new Color(0.34f, 0.10f, 0.10f);
            cBorder = new Color(1f, 0.25f, 0.25f);
        }

        fill.color = cFill;
        border.color = cBorder;

        if (fightActive) border.color = new Color(1f, 0.25f, 0.25f);
        if (highlight == 1) border.color = new Color(0.30f, 1f, 0.45f);        // compatible
        else if (highlight == 2) border.color = new Color(1f, 0.25f, 0.25f);   // no se puede
        else if (highlight == 3) border.color = new Color(1f, 0.78f, 0.25f);   // se puede, pero inadecuada
        else if (highlight == 4) border.color = new Color(0.55f, 0.90f, 1f);   // raspando

        if (blockerRoot != null) blockerRoot.gameObject.SetActive(blocked);
        RefreshDirt();
        if (outletIcon != null) outletIcon.gameObject.SetActive(hasOutlet);
    }

    public void SetFighting(bool fighting)
    {
        fightActive = fighting;
        if (!fighting) fightTimer = 0f;
        RefreshVisual();
    }

    // ------------------------------------------------------------------ logica

    public void SetDragHighlight(bool valid, bool ideal)
    {
        if (highlightBorder == null) return;
        highlightActive = valid || ideal;
        if (!highlightActive)
        {
            if (highlightRoot != null) highlightRoot.SetActive(false);
            return;
        }
        if (highlightRoot != null) highlightRoot.SetActive(true);
        if (ideal)
            highlightBorder.color = new Color(0.3f, 1f, 0.45f);
        else
            highlightBorder.color = new Color(1f, 0.78f, 0.25f);
    }

    public void ClearDragHighlight()
    {
        highlightActive = false;
        if (highlightRoot != null) highlightRoot.SetActive(false);
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsPlaying) return;

        if (highlightActive && highlightBorder != null && highlightRoot != null && highlightRoot.activeSelf)
        {
            highlightPulse += Time.deltaTime * 3f;
            float a = 0.4f + Mathf.PingPong(highlightPulse, 0.4f);
            Color c = highlightBorder.color;
            c.a = a;
            highlightBorder.color = c;
        }

        if (fightActive && border != null)
        {
            float p = 0.55f + Mathf.PingPong(Time.time * 6f, 0.45f);
            border.color = new Color(1f, 0.25f * p, 0.25f * p);
        }

        if (blocked)
        {
            if (cleaning)
            {
                cleaningLeft -= Time.deltaTime;
                float pulse = 0.65f + Mathf.PingPong(Time.time * 3f, 0.35f);
                if (border != null) border.color = new Color(0.55f, 0.90f, pulse);
                if (cleaningLeft <= 0f) EndClean();
            }
            else
            {
                blockedTime += Time.deltaTime;

                if (blockerRoot != null)
                {
                    float s = 1f + Mathf.Sin(Time.time * 4f) * 0.05f;
                    blockerRoot.localScale = new Vector3(s, s, 1f);
                }

                if (!contaminatedNeighbor && blockedTime >= 15f)
                {
                    contaminatedNeighbor = true;
                    gm.ContaminateNeighbor(this);
                }
            }
        }

    }

    /// <summary>
    /// Ahora cualquier mesa libre acepta alumnos. La "compatibilidad" ya no bloquea
    /// la asignacion: solo importa la carrera de quien ya esta sentado.
    /// </summary>
    public bool CanAccept(StudentProfile p)
    {
        if (p == null) return false;
        return IsFree;
    }

    /// <summary>
    /// La mesa es ideal si no es de otra carrera, si el alumno no necesita
    /// enchufe (o la mesa lo tiene) y si todos sus ocupantes son de la misma carrera.
    /// </summary>
    public bool MatchesProfile(StudentProfile p)
    {
        return MatchesProfile(p, false);
    }

    public bool MatchesProfile(StudentProfile p, bool needsCharge)
    {
        if (p == null) return false;
        if (exclusive && p.career != exclusiveCareer) return false;
        if (needsCharge && !hasOutlet) return false;
        return AllOccupantsSameCareer() && !HasCareerConflict;
    }

    public string RejectReason(StudentProfile p)
    {
        if (blocked) return "Mesa apartada: mantén clic para liberarla";
        if (dirty) return "Mesa sucia: mantén clic y mueve para limpiar";
        if (IsCondemned) return "Mesa contaminada por un apartado";
        if (occupants.Count >= capacity) return "Mesa ocupada";
        return "No disponible";
    }

    public string MismatchReason(StudentProfile p)
    {
        return MismatchReason(p, false);
    }

    public string MismatchReason(StudentProfile p, bool needsCharge)
    {
        if (p == null) return "Mesa inadecuada";

        if (exclusive && p.career != exclusiveCareer)
            return "Mesa exclusiva de " + StudentProfile.ShortCode(exclusiveCareer) +
                   ": se pelearán (-10% eficiencia)";

        if (needsCharge && !hasOutlet)
            return "Batería baja: necesita una mesa con enchufe";

        if (HasCareerConflict) return "Mesa con otra carrera: se pelearán (-10% eficiencia)";
        return "Mesa inadecuada";
    }

    public Vector3 SpotPosition(int index)
    {
        Transform h = transform.Find("Hueco" + (index + 1));
        if (h != null) return h.position;
        return transform.position + new Vector3(SpotOffsetX(index), -0.05f, 0f);
    }

    /// <summary>Desplazamiento local de cada hueco (0 = izquierda, 1 = derecha).</summary>
    public float SpotOffsetX(int index)
    {
        if (capacity <= 1) return 0f;
        float step = 0.5f;
        return index <= 0 ? -step : step;
    }

    public int AddOccupant(Student s)
    {
        occupants.Add(s);
        RefreshPairState();
        RefreshVisual();
        return occupants.Count - 1;
    }

    public void RemoveOccupant(Student s)
    {
        int idx = occupants.IndexOf(s);
        if (idx < 0) return;

        occupants.RemoveAt(idx);
        RefreshPairState();

        // Reacomoda a quien se queda: si el que salio era el de la izquierda,
        // el otro debe correrse a ese hueco para que no queden dos alumnos encima.
        for (int i = 0; i < occupants.Count; i++)
        {
            Student o = occupants[i];
            if (o == null) continue;
            if (o.state == StudentState.Seated || o.state == StudentState.Ready || o.state == StudentState.Packing)
                o.WalkTo(SpotPosition(i), 10f);
        }

        RefreshVisual();
    }

    void RefreshPairState()
    {
        bool shared = capacity > 1;
        bool sameCareer = AllOccupantsSameCareer();
        bool conflict = HasCareerConflict;
        pairBonus = shared && occupants.Count >= 2 && sameCareer && !conflict;

        for (int i = 0; i < occupants.Count; i++)
        {
            Student o = occupants[i];
            if (o == null) continue;
            o.sharedDouble = shared;
            o.SetCareerConflict(conflict);
        }
    }

    public void MarkDirty()
    {
        if (occupants.Count > 0) return;
        dirtAmount = 1f;
        ApplyTrashVisuals();
        RefreshVisual();
    }

    /// <summary>
    /// RASPADO: se llama mientras el jugador mantiene el clic y mueve el cursor sobre
    /// la mesa. Devuelve true cuando la mancha desaparece del todo.
    /// </summary>
    public bool Scrub(float dragDistance)
    {
        if (!dirty || dragDistance <= 0f) return false;

        float need = Mathf.Max(0.2f, scrubDistance);
        dirtAmount = Mathf.Clamp01(dirtAmount - dragDistance / need);

        if (dirtAmount <= 0.001f)
        {
            dirtAmount = 0f;
            RefreshVisual();
            AudioManager.Play(Sfx.Clean, 0.9f, 1f);
            return true;
        }

        RefreshVisual();
        return false;
    }

    public void CleanDirty()
    {
        if (!dirty) return;
        dirtAmount = 0f;
        RefreshVisual();
    }

    public void Block()
    {
        if (blocked) return;
        blocked = true;
        blockedTime = 0f;
        contaminatedNeighbor = false;
        cleaning = false;
        RefreshVisual();
    }

    public void StartClean()
    {
        if (!blocked || cleaning) return;
        cleaning = true;
        cleaningLeft = 2f;
        RefreshVisual();
    }

    void EndClean()
    {
        cleaning = false;
        blocked = false;
        blockedTime = 0f;
        RefreshVisual();
        AudioManager.Play(Sfx.Clean, 0.75f, 0.8f);
    }

    public void ForceCleanAll()
    {
        cleaning = false;
        blocked = false;
        blockedTime = 0f;
        dirtAmount = 0f;
        contaminatedUntil = 0f;
        RefreshVisual();
    }

    public void Contaminate(float seconds)
    {
        contaminatedUntil = Time.time + seconds;
        RefreshVisual();
    }
}
