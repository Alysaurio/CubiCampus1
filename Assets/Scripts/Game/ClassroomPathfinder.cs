using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sistema de navegacion 2D basado en A* sobre una cuadricula estrictamente limitada
/// al area de classroom_floor, evitando mesas (Mesa_?_Doble), el escritorio main_desk,
/// el profesor y las paredes superiores.
/// </summary>
public class ClassroomPathfinder
{
    public const float CellSize = 0.25f;

    float minX = -10.0f;
    float maxX = 11.0f;
    float minY = -3.4f;
    float maxY = 2.25f;

    int gridW;
    int gridH;
    bool[,] walkable;

    public Vector2 MinBounds => new Vector2(minX, minY);
    public Vector2 MaxBounds => new Vector2(maxX, maxY);

    public ClassroomPathfinder()
    {
        RefreshFloorBounds();
        RebuildObstacles();
    }

    public void RefreshFloorBounds()
    {
        ClassroomEnvironmentGenerator gen = Object.FindFirstObjectByType<ClassroomEnvironmentGenerator>();
        if (gen != null)
        {
            // Interior estrictamente dentro de classroom_floor (sin tocar trim ni pared superior)
            minX = gen.minCol + 0.85f;
            maxX = gen.maxCol - 0.85f;
            float bottomTileY = gen.floorStartY - (gen.floorRows - 1);
            minY = bottomTileY + 0.55f;
            maxY = gen.floorStartY + 0.25f;
        }
        else
        {
            minX = -10.15f;
            maxX = 11.15f;
            minY = -3.45f;
            maxY = 2.25f;
        }

        gridW = Mathf.Max(4, Mathf.CeilToInt((maxX - minX) / CellSize) + 1);
        gridH = Mathf.Max(4, Mathf.CeilToInt((maxY - minY) / CellSize) + 1);
        walkable = new bool[gridW, gridH];
    }

    public void RebuildObstacles()
    {
        if (walkable == null) RefreshFloorBounds();

        for (int x = 0; x < gridW; x++)
        {
            for (int y = 0; y < gridH; y++)
            {
                walkable[x, y] = true;
            }
        }

        // 1. Bloquear todas las mesas activas (Mesa_?_Doble) incluyendo sus sillas
        Seat[] seats = Object.FindObjectsByType<Seat>(FindObjectsSortMode.None);
        for (int i = 0; i < seats.Length; i++)
        {
            Seat s = seats[i];
            if (s == null || !s.gameObject.activeInHierarchy) continue;
            Vector3 p = s.transform.position;
            // Tablero visual (~1.9 ancho x 1.2 alto) + sillas debajo (hasta y - 0.85) + margen de seguridad
            BlockRect(p.x - 1.05f, p.x + 1.05f, p.y - 0.85f, p.y + 0.68f);
        }

        // 2. Bloquear escritorio del profesor (main_desk / MesaProfesor)
        GameObject mainDesk = GameObject.Find("MesaProfesor");
        if (mainDesk == null) mainDesk = GameObject.Find("main_desk");
        if (mainDesk != null && mainDesk.activeInHierarchy)
        {
            Vector3 dp = mainDesk.transform.position;
            BlockRect(dp.x - 1.2f, dp.x + 1.2f, dp.y - 0.75f, dp.y + 0.75f);
        }

        // 3. Bloquear posicion del profesor
        GameObject profesor = GameObject.Find("Profesor");
        if (profesor != null && profesor.activeInHierarchy)
        {
            Vector3 pp = profesor.transform.position;
            BlockRect(pp.x - 0.7f, pp.x + 0.7f, pp.y - 0.8f, pp.y + 0.8f);
        }
    }

    void BlockRect(float x0, float x1, float y0, float y1)
    {
        int gx0 = Mathf.Clamp(Mathf.FloorToInt((x0 - minX) / CellSize), 0, gridW - 1);
        int gx1 = Mathf.Clamp(Mathf.CeilToInt((x1 - minX) / CellSize), 0, gridW - 1);
        int gy0 = Mathf.Clamp(Mathf.FloorToInt((y0 - minY) / CellSize), 0, gridH - 1);
        int gy1 = Mathf.Clamp(Mathf.CeilToInt((y1 - minY) / CellSize), 0, gridH - 1);

        for (int x = gx0; x <= gx1; x++)
        {
            for (int y = gy0; y <= gy1; y++)
            {
                walkable[x, y] = false;
            }
        }
    }

    public Vector2Int WorldToGrid(Vector2 world)
    {
        int gx = Mathf.Clamp(Mathf.RoundToInt((world.x - minX) / CellSize), 0, gridW - 1);
        int gy = Mathf.Clamp(Mathf.RoundToInt((world.y - minY) / CellSize), 0, gridH - 1);
        return new Vector2Int(gx, gy);
    }

    public Vector2 GridToWorld(int gx, int gy)
    {
        return new Vector2(minX + gx * CellSize, minY + gy * CellSize);
    }

    public bool IsWalkableGrid(int gx, int gy)
    {
        if (gx < 0 || gy < 0 || gx >= gridW || gy >= gridH) return false;
        return walkable[gx, gy];
    }

    public bool IsWalkableWorld(Vector2 world)
    {
        if (world.x < minX || world.x > maxX || world.y < minY || world.y > maxY) return false;
        Vector2Int g = WorldToGrid(world);
        return IsWalkableGrid(g.x, g.y);
    }

    public Vector2Int FindNearestWalkableCell(Vector2Int origin)
    {
        if (IsWalkableGrid(origin.x, origin.y)) return origin;

        int maxRadius = Mathf.Max(gridW, gridH);
        for (int r = 1; r <= maxRadius; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                int x1 = origin.x + dx;
                int yTop = origin.y + r;
                int yBot = origin.y - r;
                if (IsWalkableGrid(x1, yTop)) return new Vector2Int(x1, yTop);
                if (IsWalkableGrid(x1, yBot)) return new Vector2Int(x1, yBot);
            }
            for (int dy = -r + 1; dy <= r - 1; dy++)
            {
                int y1 = origin.y + dy;
                int xLeft = origin.x - r;
                int xRight = origin.x + r;
                if (IsWalkableGrid(xLeft, y1)) return new Vector2Int(xLeft, y1);
                if (IsWalkableGrid(xRight, y1)) return new Vector2Int(xRight, y1);
            }
        }
        return origin;
    }

    public Vector2 ClampToWalkableFloor(Vector2 world)
    {
        Vector2 clamped = new Vector2(
            Mathf.Clamp(world.x, minX, maxX),
            Mathf.Clamp(world.y, minY, maxY)
        );
        Vector2Int g = FindNearestWalkableCell(WorldToGrid(clamped));
        return GridToWorld(g.x, g.y);
    }

    public Vector2 GetRandomWalkablePoint(float minWorldX, float maxWorldX, float minWorldY, float maxWorldY)
    {
        float x0 = Mathf.Clamp(minWorldX, minX, maxX);
        float x1 = Mathf.Clamp(maxWorldX, minX, maxX);
        float y0 = Mathf.Clamp(minWorldY, minY, maxY);
        float y1 = Mathf.Clamp(maxWorldY, minY, maxY);

        for (int tries = 0; tries < 40; tries++)
        {
            Vector2 candidate = new Vector2(Random.Range(x0, x1), Random.Range(y0, y1));
            Vector2Int g = WorldToGrid(candidate);
            if (IsWalkableGrid(g.x, g.y))
                return GridToWorld(g.x, g.y);
        }

        return ClampToWalkableFloor(new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f));
    }

    static readonly int[] DirX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    static readonly int[] DirY = { 0, 0, 1, -1, 1, -1, 1, -1 };
    static readonly float[] DirCost = { 1f, 1f, 1f, 1f, 1.4142f, 1.4142f, 1.4142f, 1.4142f };

    public List<Vector2> FindPath(Vector2 startWorld, Vector2 targetWorld)
    {
        List<Vector2> result = new List<Vector2>();
        if (walkable == null) RebuildObstacles();

        Vector2Int start = FindNearestWalkableCell(WorldToGrid(startWorld));
        Vector2Int goal = FindNearestWalkableCell(WorldToGrid(targetWorld));

        if (start == goal)
        {
            result.Add(GridToWorld(goal.x, goal.y));
            return result;
        }

        int total = gridW * gridH;
        float[] gScore = new float[total];
        float[] fScore = new float[total];
        int[] cameFrom = new int[total];
        bool[] closed = new bool[total];
        bool[] inOpen = new bool[total];

        for (int i = 0; i < total; i++)
        {
            gScore[i] = float.PositiveInfinity;
            fScore[i] = float.PositiveInfinity;
            cameFrom[i] = -1;
        }

        int startIdx = start.y * gridW + start.x;
        int goalIdx = goal.y * gridW + goal.x;

        gScore[startIdx] = 0f;
        fScore[startIdx] = Heuristic(start.x, start.y, goal.x, goal.y);

        List<int> open = new List<int>(64);
        open.Add(startIdx);
        inOpen[startIdx] = true;

        int foundIdx = -1;
        int closestIdx = startIdx;
        float closestH = fScore[startIdx];

        while (open.Count > 0)
        {
            int bestPos = 0;
            int current = open[0];
            float bestF = fScore[current];
            for (int i = 1; i < open.Count; i++)
            {
                int idx = open[i];
                if (fScore[idx] < bestF)
                {
                    bestF = fScore[idx];
                    current = idx;
                    bestPos = i;
                }
            }

            if (current == goalIdx)
            {
                foundIdx = current;
                break;
            }

            open[bestPos] = open[open.Count - 1];
            open.RemoveAt(open.Count - 1);
            inOpen[current] = false;
            closed[current] = true;

            int cx = current % gridW;
            int cy = current / gridW;

            float hCurr = Heuristic(cx, cy, goal.x, goal.y);
            if (hCurr < closestH)
            {
                closestH = hCurr;
                closestIdx = current;
            }

            for (int d = 0; d < 8; d++)
            {
                int nx = cx + DirX[d];
                int ny = cy + DirY[d];
                if (!IsWalkableGrid(nx, ny)) continue;

                // Evitar cortar esquinas diagonales a traves de obstaculos
                if (d >= 4)
                {
                    if (!IsWalkableGrid(cx + DirX[d], cy) || !IsWalkableGrid(cx, cy + DirY[d]))
                        continue;
                }

                int nIdx = ny * gridW + nx;
                if (closed[nIdx]) continue;

                float tentativeG = gScore[current] + DirCost[d];
                if (tentativeG < gScore[nIdx])
                {
                    cameFrom[nIdx] = current;
                    gScore[nIdx] = tentativeG;
                    fScore[nIdx] = tentativeG + Heuristic(nx, ny, goal.x, goal.y);
                    if (!inOpen[nIdx])
                    {
                        open.Add(nIdx);
                        inOpen[nIdx] = true;
                    }
                }
            }
        }

        int trace = foundIdx >= 0 ? foundIdx : closestIdx;
        List<Vector2Int> gridPath = new List<Vector2Int>();
        while (trace >= 0)
        {
            gridPath.Add(new Vector2Int(trace % gridW, trace / gridW));
            if (trace == startIdx) break;
            trace = cameFrom[trace];
        }
        gridPath.Reverse();

        if (gridPath.Count <= 1)
        {
            result.Add(GridToWorld(goal.x, goal.y));
            return result;
        }

        // Suavizado simple: conservar solo nodos donde cambia la direccion o el destino final
        result.Add(GridToWorld(gridPath[0].x, gridPath[0].y));
        for (int i = 1; i < gridPath.Count - 1; i++)
        {
            Vector2Int prevDir = gridPath[i] - gridPath[i - 1];
            Vector2Int nextDir = gridPath[i + 1] - gridPath[i];
            if (prevDir != nextDir)
            {
                result.Add(GridToWorld(gridPath[i].x, gridPath[i].y));
            }
        }
        result.Add(GridToWorld(gridPath[gridPath.Count - 1].x, gridPath[gridPath.Count - 1].y));

        // Saltar el primer punto si ya estamos practicamente encima
        if (result.Count > 1 && Vector2.Distance(startWorld, result[0]) < CellSize * 0.8f)
        {
            result.RemoveAt(0);
        }

        return result;
    }

    static float Heuristic(int x1, int y1, int x2, int y2)
    {
        float dx = Mathf.Abs(x1 - x2);
        float dy = Mathf.Abs(y1 - y2);
        return (dx + dy) + (1.4142f - 2f) * Mathf.Min(dx, dy);
    }
}
