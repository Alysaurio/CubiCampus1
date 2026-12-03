using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controlador del Perrito Comando que persigue a Doro usando pathfinding A*
/// estrictamente sobre classroom_floor y sale por la puerta superior classroom_door.
/// </summary>
public class PerritoComandoController : MonoBehaviour
{
    public enum PerritoState
    {
        ChasingDoro,
        ExitingToDoor
    }

    public float chaseSpeed = 4.95f;
    public float exitSpeed = 4.6f;
    public float catchDistance = 0.5f;
    public float animFps = 10f;

    SpecialEventsManager manager;
    ClassroomPathfinder pathfinder;
    DoroController targetDoro;
    SpriteRenderer sr;
    Sprite[] frames;

    PerritoState state;
    Vector2 exitDoorFloorPos;
    readonly List<Vector2> path = new List<Vector2>();
    int pathIndex;

    float repathTimer;
    float animTimer;
    int frameIndex;

    public void Initialize(
        SpecialEventsManager mgr,
        ClassroomPathfinder nav,
        Sprite[] perritoSprites,
        DoroController doro,
        Vector2 exitFloorPosition)
    {
        manager = mgr;
        pathfinder = nav;
        frames = perritoSprites;
        targetDoro = doro;
        exitDoorFloorPos = exitFloorPosition;

        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default";
        sr.sortingOrder = 16;
        sr.color = Color.white;

        Material litMat = Student.GetLitMaterial();
        if (litMat != null) sr.sharedMaterial = litMat;

        transform.localScale = new Vector3(1.45f, 1.45f, 1f);

        if (frames != null && frames.Length > 0) sr.sprite = frames[0];

        if (targetDoro != null)
        {
            state = PerritoState.ChasingDoro;
            targetDoro.OnPerritoSpawned();
            SetPathTo(targetDoro.transform.position);
        }
        else
        {
            StartExitToDoor();
        }
    }

    public void OnDoroEscaped()
    {
        if (state != PerritoState.ExitingToDoor)
        {
            StartExitToDoor();
        }
    }

    void StartExitToDoor()
    {
        state = PerritoState.ExitingToDoor;
        targetDoro = null;
        SetPathTo(exitDoorFloorPos);
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.IsPaused) return;

        float dt = Time.deltaTime;
        UpdateAnimation(dt);

        if (state == PerritoState.ChasingDoro)
        {
            if (targetDoro == null || targetDoro.IsCaught)
            {
                StartExitToDoor();
                return;
            }

            float distToDoro = Vector2.Distance(transform.position, targetDoro.transform.position);
            if (distToDoro < catchDistance)
            {
                targetDoro.OnCaughtByPerrito();
                StartExitToDoor();
                return;
            }

            repathTimer -= dt;
            if (repathTimer <= 0f || HasReachedEndOfPath())
            {
                repathTimer = 0.25f;
                SetPathTo(targetDoro.transform.position);
            }

            MoveAlongPath(chaseSpeed, dt);
        }
        else
        {
            MoveAlongPath(exitSpeed, dt);
            if (HasReachedEndOfPath() || Vector2.Distance(transform.position, exitDoorFloorPos) <= 0.55f)
            {
                if (manager != null) manager.NotifyPerritoExited(this);
                Destroy(gameObject);
            }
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

            nextPos.x = Mathf.Clamp(nextPos.x, pathfinder.MinBounds.x, pathfinder.MaxBounds.x);
            nextPos.y = Mathf.Clamp(nextPos.y, pathfinder.MinBounds.y, pathfinder.MaxBounds.y);
            transform.position = new Vector3(nextPos.x, nextPos.y, 0f);

            // Por defecto perritocomando mira a la derecha
            if (velocity.x > 0.05f) sr.flipX = false;
            else if (velocity.x < -0.05f) sr.flipX = true;
        }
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

    void UpdateAnimation(float dt)
    {
        if (sr == null || frames == null || frames.Length == 0) return;

        animTimer += dt * animFps;
        int nextFrame = Mathf.FloorToInt(animTimer) % frames.Length;
        if (nextFrame != frameIndex || sr.sprite == null)
        {
            frameIndex = nextFrame;
            sr.sprite = frames[frameIndex];
        }
    }
}
