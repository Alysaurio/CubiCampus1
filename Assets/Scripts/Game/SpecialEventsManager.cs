using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestor de eventos especiales en partida (persecucion aleatoria entre Doro y Perrito Comando).
/// Evalua apariciones cada 12 a 15 segundos con alta probabilidad, garantiza al menos
/// 1 aparicion tras 25-35 segundos si aun no ocurrio, y limita estrictamente a 2 eventos por nivel.
/// </summary>
public class SpecialEventsManager : MonoBehaviour
{
    public static SpecialEventsManager Instance { get; private set; }

    [Header("Frecuencia y Límite por Nivel")]
    [Tooltip("Tiempo mínimo en segundos entre evaluaciones de aparición.")]
    public float minCheckInterval = 12f;
    [Tooltip("Tiempo máximo en segundos entre evaluaciones de aparición.")]
    public float maxCheckInterval = 15f;
    [Tooltip("Probabilidad (0 a 1) en cada evaluación de invocar el evento (60% = 0.60).")]
    [Range(0f, 1f)] public float spawnChance = 0.60f;
    [Tooltip("Límite máximo estricto de eventos de Doro y Perrito por nivel.")]
    public int maxEventsPerLevel = 2;
    [Tooltip("Segundos mínimos tras iniciar el nivel para garantizar el primer evento si aún no ocurrió.")]
    public float guaranteedFirstMinSeconds = 25f;
    [Tooltip("Segundos máximos tras iniciar el nivel para garantizar el primer evento si aún no ocurrió.")]
    public float guaranteedFirstMaxSeconds = 35f;
    [Tooltip("Probabilidad de que Doro aparezca caminando lento (dorowalking) vs corriendo (dororunning).")]
    [Range(0f, 1f)] public float walkingSpawnChance = 0.65f;

    [Header("Estado del Nivel")]
    public int eventsTriggeredThisLevel;

    [Header("Frames de Animación (wtfxd)")]
    public Sprite[] doroWalkingFrames;
    public Sprite[] doroRunningFrames;
    public Sprite[] doroScaredFrames;
    public Sprite[] perritoComandoFrames;

    ClassroomPathfinder pathfinder;
    DoroController activeDoro;
    PerritoComandoController activePerrito;
    float checkTimer;
    float levelElapsedTime;
    float guaranteedFirstAt;

    public bool EventActive => activeDoro != null || activePerrito != null;
    public bool CanSpawnMoreThisLevel => eventsTriggeredThisLevel < maxEventsPerLevel;

    public static SpecialEventsManager Ensure()
    {
        if (Instance != null) return Instance;
        SpecialEventsManager existing = FindFirstObjectByType<SpecialEventsManager>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }
        GameObject go = new GameObject("SpecialEventsManager");
        Instance = go.AddComponent<SpecialEventsManager>();
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        EnsureSpritesLoaded();
    }

    void Start()
    {
        pathfinder = new ClassroomPathfinder();
        ResetLevelState();
    }

    public void ResetLevelState()
    {
        eventsTriggeredThisLevel = 0;
        levelElapsedTime = 0f;
        guaranteedFirstAt = UnityEngine.Random.Range(
            Mathf.Min(guaranteedFirstMinSeconds, guaranteedFirstMaxSeconds),
            Mathf.Max(guaranteedFirstMinSeconds, guaranteedFirstMaxSeconds));
        ScheduleNextCheck();
    }

    void ScheduleNextCheck()
    {
        float lo = Mathf.Max(1f, Mathf.Min(minCheckInterval, maxCheckInterval));
        float hi = Mathf.Max(lo, Mathf.Max(minCheckInterval, maxCheckInterval));
        checkTimer = UnityEngine.Random.Range(lo, hi);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsPlaying || gm.IsPaused) return;
        if (!CanSpawnMoreThisLevel) return;

        float dt = Time.deltaTime;
        levelElapsedTime += dt;

        if (EventActive) return;

        // Garantizar al menos 1 aparicion tras 25-35 segundos del nivel si aun no ocurrio ninguna
        if (eventsTriggeredThisLevel == 0 && levelElapsedTime >= guaranteedFirstAt)
        {
            TriggerDoroEvent();
            ScheduleNextCheck();
            return;
        }

        checkTimer -= dt;
        if (checkTimer <= 0f)
        {
            ScheduleNextCheck();
            if (UnityEngine.Random.value <= spawnChance)
            {
                TriggerDoroEvent();
            }
        }
    }

    [ContextMenu("Trigger Doro Event")]
    public void TriggerDoroEvent()
    {
        if (EventActive || !CanSpawnMoreThisLevel) return;

        EnsureSpritesLoaded();
        if (pathfinder == null) pathfinder = new ClassroomPathfinder();
        pathfinder.RefreshFloorBounds();
        pathfinder.RebuildObstacles();

        Vector2 spawnPos = GetSpawnDoorPosition();
        Vector2 exitPos = GetUpperExitDoorPosition();

        GameObject doroGO = new GameObject("Doro");
        doroGO.transform.position = new Vector3(spawnPos.x, spawnPos.y, 0f);
        activeDoro = doroGO.AddComponent<DoroController>();

        eventsTriggeredThisLevel++;

        bool startRunning = UnityEngine.Random.value > walkingSpawnChance;
        activeDoro.Initialize(
            this,
            pathfinder,
            doroWalkingFrames,
            doroRunningFrames,
            doroScaredFrames,
            exitPos,
            startRunning
        );
    }

    public void SpawnPerritoComando(DoroController doro)
    {
        if (activePerrito != null || doro == null) return;

        EnsureSpritesLoaded();
        if (pathfinder == null) pathfinder = new ClassroomPathfinder();
        pathfinder.RebuildObstacles();

        Vector2 spawnPos = GetSpawnDoorPosition();
        Vector2 exitPos = GetUpperExitDoorPosition();

        GameObject perritoGO = new GameObject("PerritoComando");
        perritoGO.transform.position = new Vector3(spawnPos.x, spawnPos.y, 0f);
        activePerrito = perritoGO.AddComponent<PerritoComandoController>();
        activePerrito.Initialize(
            this,
            pathfinder,
            perritoComandoFrames,
            doro,
            exitPos
        );
    }

    public void NotifyDoroExited(DoroController doro, bool escaped)
    {
        if (activeDoro == doro) activeDoro = null;
        if (escaped && activePerrito != null)
        {
            activePerrito.OnDoroEscaped();
        }
        if (!EventActive && CanSpawnMoreThisLevel)
        {
            ScheduleNextCheck();
        }
    }

    public void NotifyPerritoExited(PerritoComandoController perrito)
    {
        if (activePerrito == perrito) activePerrito = null;
        if (!EventActive && CanSpawnMoreThisLevel)
        {
            ScheduleNextCheck();
        }
    }

    Vector2 GetSpawnDoorPosition()
    {
        GameObject puerta1 = GameObject.Find("puerta1");
        if (puerta1 != null)
            return pathfinder.ClampToWalkableFloor(puerta1.transform.position);

        GameManager gm = GameManager.Instance;
        if (gm != null)
            return pathfinder.ClampToWalkableFloor(gm.DoorPosition);

        GameObject puntoPuerta = GameObject.Find("PuntoPuerta");
        if (puntoPuerta != null)
            return pathfinder.ClampToWalkableFloor(puntoPuerta.transform.position);

        return pathfinder.ClampToWalkableFloor(new Vector2(-7.95f, -3.4f));
    }

    Vector2 GetUpperExitDoorPosition()
    {
        GameObject door = GameObject.Find("classroom_door");
        if (door == null)
        {
            GameObject decor = GameObject.Find("DecoracionSuperior");
            if (decor != null)
            {
                Transform t = decor.transform.Find("Door");
                if (t != null) door = t.gameObject;
            }
        }
        if (door == null) door = GameObject.Find("Door");

        if (door != null)
        {
            // Umbral superior del piso justo delante de la puerta classroom_door (Y = 2.15)
            Vector2 threshold = new Vector2(door.transform.position.x, pathfinder.MaxBounds.y - 0.1f);
            return pathfinder.ClampToWalkableFloor(threshold);
        }

        return pathfinder.ClampToWalkableFloor(new Vector2(-8.0f, 2.15f));
    }

    public void EnsureSpritesLoaded()
    {
        if (!HasValidUniformFrames(doroWalkingFrames, 6, 40f))
            doroWalkingFrames = LoadSheetFrames("Wtfxd/dorowalking_32x32_sheet", "Assets/Sprites/wtfxd/dorowalking_32x32_sheet.png");

        if (!HasFrames(doroRunningFrames))
            doroRunningFrames = LoadSheetFrames("Wtfxd/dororunning_32x32_sheet", "Assets/Sprites/wtfxd/dororunning_32x32_sheet.png");

        if (!HasFrames(doroScaredFrames))
            doroScaredFrames = LoadSheetFrames("Wtfxd/doroscared_32x32_sheet", "Assets/Sprites/wtfxd/doroscared_32x32_sheet.png");

        if (!HasFrames(perritoComandoFrames))
            perritoComandoFrames = LoadSheetFrames("Wtfxd/Perritocomando_32x32_sheet", "Assets/Sprites/wtfxd/Perritocomando_32x32_sheet.png");
    }

    static bool HasFrames(Sprite[] arr)
    {
        return arr != null && arr.Length > 0 && arr[0] != null;
    }

    static bool HasValidUniformFrames(Sprite[] arr, int expectedMinCount, float maxFrameWidthPx)
    {
        if (arr == null || arr.Length < expectedMinCount) return false;
        for (int i = 0; i < arr.Length; i++)
        {
            if (arr[i] == null || arr[i].rect.width > maxFrameWidthPx) return false;
        }
        return true;
    }

    static Sprite[] LoadSheetFrames(string resourcesPath, string editorAssetPath)
    {
        List<Sprite> list = new List<Sprite>();

        Sprite[] resSprites = Resources.LoadAll<Sprite>(resourcesPath);
        if (resSprites != null && resSprites.Length > 0)
        {
            list.AddRange(resSprites);
        }
#if UNITY_EDITOR
        if (list.Count == 0)
        {
            UnityEngine.Object[] objs = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(editorAssetPath);
            if (objs != null)
            {
                for (int i = 0; i < objs.Length; i++)
                {
                    if (objs[i] is Sprite sp) list.Add(sp);
                }
            }
        }
#endif
        list.Sort(CompareSpriteFrameNames);
        return list.ToArray();
    }

    static int CompareSpriteFrameNames(Sprite a, Sprite b)
    {
        if (a == null && b == null) return 0;
        if (a == null) return -1;
        if (b == null) return 1;
        int idxA = ExtractTrailingNumber(a.name);
        int idxB = ExtractTrailingNumber(b.name);
        if (idxA != idxB) return idxA.CompareTo(idxB);
        return string.Compare(a.name, b.name, StringComparison.Ordinal);
    }

    static int ExtractTrailingNumber(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int sep = s.LastIndexOf('_');
        if (sep >= 0 && sep + 1 < s.Length && int.TryParse(s.Substring(sep + 1), out int n))
            return n;
        return 0;
    }
}
