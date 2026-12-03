using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controlador y maquina de estados para el evento especial de Doro.
/// Navega exclusivamente por classroom_floor usando ClassroomPathfinder (A*).
/// </summary>
public class DoroController : MonoBehaviour
{
    public enum DoroState
    {
        Walking,
        RunningToExit,
        FleeingToCorner,
        ScaredInCorner,
        ExitingAfterScared
    }

    public enum DoroAnim
    {
        Walking,
        Running,
        Scared
    }

    public float walkSpeed = 1.75f;
    public float runSpeed = 4.25f;
    public float panicRunSpeed = 4.9f;
    public float walkFps = 7f;
    public float runFps = 11f;
    public float scaredFps = 12f;

    SpecialEventsManager manager;
    ClassroomPathfinder pathfinder;
    SpriteRenderer sr;

    Sprite[] walkingFrames;
    Sprite[] runningFrames;
    Sprite[] scaredFrames;

    DoroState state;
    DoroAnim currentAnim;
    float animTimer;
    int frameIndex;
    bool facingRight = true;

    Vector2 exitDoorFloorPos;
    Vector2 scaredCornerPos;
    readonly List<Vector2> path = new List<Vector2>();
    int pathIndex;

    float perritoSpawnDelay;
    bool perritoRequested;
    bool caught;
    float scaredTimer;
    float repathTimer;

    public DoroState State => state;
    public bool IsCaught => caught;

    public void Initialize(
        SpecialEventsManager mgr,
        ClassroomPathfinder nav,
        Sprite[] walkSprites,
        Sprite[] runSprites,
        Sprite[] scaredSprites,
        Vector2 exitFloorPosition,
        bool startRunning)
    {
        manager = mgr;
        pathfinder = nav;
        walkingFrames = walkSprites;
        runningFrames = runSprites;
        scaredFrames = scaredSprites;
        exitDoorFloorPos = exitFloorPosition;

        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default";
        sr.sortingOrder = 15;
        sr.color = Color.white;

        Material litMat = Student.GetLitMaterial();
        if (litMat != null) sr.sharedMaterial = litMat;

        transform.localScale = new Vector3(1.45f, 1.45f, 1f);

        // Elegir una esquina superior del piso (lejos de la puerta en X = -8)
        scaredCornerPos = PickUpperCornerFarFromDoor();

        if (startRunning)
        {
            SetState(DoroState.RunningToExit);
            // Comenzar corriendo hacia un punto intermedio en el aula y luego a la puerta
            Vector2 detour = pathfinder.GetRandomWalkablePoint(-2.5f, 9.5f, -2.5f, 1.8f);
            BuildPathThrough(detour, exitDoorFloorPos);
            perritoSpawnDelay = Random.Range(0.7f, 1.3f);
            perritoRequested = false;
        }
        else
        {
            SetState(DoroState.Walking);
            Vector2 roamTarget = pathfinder.GetRandomWalkablePoint(-3.5f, 8.5f, -2.8f, 1.6f);
            SetPathTo(roamTarget);
            perritoSpawnDelay = Random.Range(2.4f, 4.0f);
            perritoRequested = false;
        }

        ApplyFrame(0);
    }

    Vector2 PickUpperCornerFarFromDoor()
    {
        // Puerta superior esta alrededor de X = -8. Esquina superior derecha (X ~ 10, Y ~ 2) esta lejos de la puerta.
        Vector2 farRightCorner = new Vector2(pathfinder.MaxBounds.x - 0.6f, pathfinder.MaxBounds.y - 0.2f);
        Vector2 farLeftCorner = new Vector2(-9.0f, 2.0f);

        Vector2 chosen = Mathf.Abs(farRightCorner.x - exitDoorFloorPos.x) >= Mathf.Abs(farLeftCorner.x - exitDoorFloorPos.x)
            ? farRightCorner
            : farLeftCorner;

        return pathfinder.ClampToWalkableFloor(chosen);
    }

    public void OnPerritoSpawned()
    {
        perritoRequested = true;
        if (state == DoroState.Walking)
        {
            // Reaccion inmediata: cambia a dororunning y aumenta drasticamente la velocidad
            SetState(DoroState.RunningToExit);
            SetPathTo(exitDoorFloorPos);
        }
    }

    public void OnCaughtByPerrito()
    {
        if (caught) return;
        caught = true;
        SetState(DoroState.FleeingToCorner);
        SetPathTo(scaredCornerPos);
    }

    void SetState(DoroState next)
    {
        state = next;
        switch (state)
        {
            case DoroState.Walking:
                SetAnimation(DoroAnim.Walking);
                break;
            case DoroState.RunningToExit:
            case DoroState.FleeingToCorner:
            case DoroState.ExitingAfterScared:
                SetAnimation(DoroAnim.Running);
                break;
            case DoroState.ScaredInCorner:
                SetAnimation(DoroAnim.Scared);
                scaredTimer = Random.Range(8f, 10f);
                path.Clear();
                pathIndex = 0;
                break;
        }
    }

    void SetAnimation(DoroAnim anim)
    {
        if (currentAnim == anim && sr != null && sr.sprite != null) return;
        currentAnim = anim;
        animTimer = 0f;
        frameIndex = 0;
        ApplyFrame(0);
        ApplyFlip();
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.IsPaused) return;

        float dt = Time.deltaTime;
        UpdateAnimation(dt);

        if (!perritoRequested && (state == DoroState.Walking || state == DoroState.RunningToExit))
        {
            perritoSpawnDelay -= dt;
            if (perritoSpawnDelay <= 0f)
            {
                perritoRequested = true;
                if (manager != null) manager.SpawnPerritoComando(this);
            }
        }

        switch (state)
        {
            case DoroState.Walking:
                MoveAlongPath(walkSpeed, dt);
                if (HasReachedEndOfPath())
                {
                    Vector2 nextRoam = pathfinder.GetRandomWalkablePoint(-5f, 9f, -2.8f, 1.8f);
                    SetPathTo(nextRoam);
                }
                break;

            case DoroState.RunningToExit:
                MoveAlongPath(runSpeed, dt);
                repathTimer -= dt;
                if (HasReachedEndOfPath())
                {
                    if (Vector2.Distance(transform.position, exitDoorFloorPos) <= 0.65f)
                    {
                        ExitThroughDoor(true);
                        return;
                    }
                    SetPathTo(exitDoorFloorPos);
                }
                else if (repathTimer <= 0f)
                {
                    repathTimer = 1.5f;
                    // Si el destino final actual no es la puerta, asegurar ir hacia ella
                    if (path.Count > 0 && Vector2.Distance(path[path.Count - 1], exitDoorFloorPos) > 1.0f &&
                        Vector2.Distance(transform.position, path[path.Count - 1]) < 0.7f)
                    {
                        SetPathTo(exitDoorFloorPos);
                    }
                }
                break;

            case DoroState.FleeingToCorner:
                MoveAlongPath(panicRunSpeed, dt);
                if (HasReachedEndOfPath() || Vector2.Distance(transform.position, scaredCornerPos) <= 0.45f)
                {
                    SetState(DoroState.ScaredInCorner);
                }
                break;

            case DoroState.ScaredInCorner:
                scaredTimer -= dt;
                if (scaredTimer <= 0f)
                {
                    SetState(DoroState.ExitingAfterScared);
                    SetPathTo(exitDoorFloorPos);
                }
                break;

            case DoroState.ExitingAfterScared:
                MoveAlongPath(runSpeed, dt);
                if (HasReachedEndOfPath() || Vector2.Distance(transform.position, exitDoorFloorPos) <= 0.55f)
                {
                    ExitThroughDoor(false);
                    return;
                }
                break;
        }
    }

    void MoveAlongPath(float speed, float dt)
    {
        if (path.Count == 0 || pathIndex >= path.Count) return;

        Vector2 pos = transform.position;
        Vector2 target = path[pathIndex];
        Vector2 diff = target - pos;
        float dist = diff.magnitude;

        if (dist <= 0.12f)
        {
            pathIndex++;
            if (pathIndex >= path.Count) return;
            target = path[pathIndex];
            diff = target - pos;
            dist = diff.magnitude;
        }

        if (dist > 0.0001f)
        {
            Vector2 dir = diff / dist;
            Vector2 velocity = dir * speed;
            Vector2 nextPos = Vector2.MoveTowards(pos, target, speed * dt);

            // Garantizar que nunca salga de los limites del piso
            nextPos.x = Mathf.Clamp(nextPos.x, pathfinder.MinBounds.x, pathfinder.MaxBounds.x);
            nextPos.y = Mathf.Clamp(nextPos.y, pathfinder.MinBounds.y, pathfinder.MaxBounds.y);
            transform.position = new Vector3(nextPos.x, nextPos.y, 0f);

            UpdateFacing(velocity.x);
        }
    }

    void UpdateFacing(float velX)
    {
        if (velX > 0.05f)
        {
            facingRight = true;
            ApplyFlip();
        }
        else if (velX < -0.05f)
        {
            facingRight = false;
            ApplyFlip();
        }
    }

    void ApplyFlip()
    {
        if (sr == null) return;
        // Por defecto los sprites miran a la derecha, excepto dorowalking que mira a la izquierda.
        bool baseFacesLeft = (currentAnim == DoroAnim.Walking);
        sr.flipX = baseFacesLeft ? facingRight : !facingRight;
    }

    bool HasReachedEndOfPath()
    {
        return path.Count == 0 || pathIndex >= path.Count;
    }

    void SetPathTo(Vector2 destination)
    {
        path.Clear();
        pathIndex = 0;
        if (pathfinder == null) return;

        List<Vector2> computed = pathfinder.FindPath(transform.position, destination);
        path.AddRange(computed);
    }

    void BuildPathThrough(Vector2 midPoint, Vector2 finalDestination)
    {
        path.Clear();
        pathIndex = 0;
        if (pathfinder == null) return;

        List<Vector2> leg1 = pathfinder.FindPath(transform.position, midPoint);
        List<Vector2> leg2 = pathfinder.FindPath(midPoint, finalDestination);
        path.AddRange(leg1);
        path.AddRange(leg2);
    }

    void ExitThroughDoor(bool escaped)
    {
        if (manager != null) manager.NotifyDoroExited(this, escaped);
        Destroy(gameObject);
    }

    void UpdateAnimation(float dt)
    {
        Sprite[] frames = GetActiveFrames();
        if (frames == null || frames.Length == 0) return;

        float fps = currentAnim == DoroAnim.Walking ? walkFps
                  : (currentAnim == DoroAnim.Running ? runFps : scaredFps);

        animTimer += dt * fps;
        int nextFrame = Mathf.FloorToInt(animTimer) % frames.Length;
        if (nextFrame != frameIndex || sr.sprite == null)
        {
            frameIndex = nextFrame;
            ApplyFrame(frameIndex);
        }
    }

    void ApplyFrame(int idx)
    {
        Sprite[] frames = GetActiveFrames();
        if (sr == null || frames == null || frames.Length == 0) return;
        sr.sprite = frames[Mathf.Clamp(idx, 0, frames.Length - 1)];
    }

    Sprite[] GetActiveFrames()
    {
        switch (currentAnim)
        {
            case DoroAnim.Walking: return walkingFrames;
            case DoroAnim.Scared: return scaredFrames;
            default: return runningFrames;
        }
    }
}
