using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class BoardVisualizer : MonoBehaviour
{
    [Header("Board Layout")]
    [SerializeField] private float cellStep = 0.86f;

    [Header("Fall Animation")]
    [SerializeField] private float fallStartSpeed = 2.5f;
    [SerializeField] private float fallAcceleration = 28f;
    [SerializeField] private float spawnRowsAboveBoard = 2f;

    [Header("Visual Sources")]
    [SerializeField] private BlockConfig blockConfig;
    [SerializeField] private Sprite intactBoxSprite;
    [SerializeField] private Sprite damagedBoxSprite;

    //ilk amacım performans olduğu için tilemap kullanmaya karar verdim (game object ve objectpooling yerine)
    [Header("Tilemap")] 
    [SerializeField] private Grid gridRoot;
    [SerializeField] private Tilemap boardTilemap;
    [SerializeField] private TilemapRenderer boardTilemapRenderer;

    private class CellView
    {
        public int CellValue;
        public int GroupSize = 1;
        public int BoxHealth;
        public bool IsFalling;
        public Coroutine FallRoutine;
    }

    //tekrar tekrar tile createlememek için
    private readonly Dictionary<Sprite, Tile> tileCache = new Dictionary<Sprite, Tile>(); 

    private CellView[,] cellViews;
    private Action allFallsCompletedHandler;
    private int activeFallCount;
    private int colorCount;
    private int width;
    private int height;

    public float CellStep => cellStep;
    public bool CanSpawnBoxes => intactBoxSprite != null && damagedBoxSprite != null;
    public bool HasActiveAnimations => activeFallCount > 0;

    public void Initialize(int boardWidth, int boardHeight, int blockColorCount, Action onAllFallsCompleted)
    {
        width = boardWidth;
        height = boardHeight;
        colorCount = blockColorCount;
        allFallsCompletedHandler = onAllFallsCompleted;

        EnsureVisualSources();
        EnsureTilemapInfrastructure();
        ConfigureGrid();

        cellViews = new CellView[width, height];
        activeFallCount = 0;
        boardTilemap.ClearAllTiles();
    }

    public void SpawnCell(int x, int y, int cellValue, bool animateFall, int spawnIndex)
    {
        CellView cellView = new CellView
        {
            CellValue = cellValue,
            GroupSize = 1,
            BoxHealth = IsBox(cellValue) ? GetBoxHealth(cellValue) : 0
        };

        cellViews[x, y] = cellView;
        RefreshCell(x, y);

        if (!animateFall)
            return;

        Vector3 startPosition = GridToLocal(x, height + spawnRowsAboveBoard + spawnIndex);
        Vector3 targetPosition = GridToLocal(x, y);
        StartCellFall(cellView, x, y, startPosition - targetPosition);
    }

    public void MoveCell(int fromX, int fromY, int toX, int toY)
    {
        CellView cellView = cellViews[fromX, fromY];
        cellViews[fromX, fromY] = null;
        ClearCell(fromX, fromY);
        cellViews[toX, toY] = cellView;

        if (cellView == null)
            return;

        RefreshCell(toX, toY);
        Vector3 offset = GridToLocal(fromX, fromY) - GridToLocal(toX, toY);
        StartCellFall(cellView, toX, toY, offset);
    }

    public void UpdateBoxHealth(int x, int y, int health)
    {
        CellView cellView = cellViews[x, y];
        if (cellView == null)
            return;

        cellView.BoxHealth = health;
        RefreshCell(x, y);
    }

    public void RemoveCell(int x, int y)
    {
        CellView cellView = cellViews[x, y];
        if (cellView == null)
            return;

        StopCellFall(cellView, x, y, true);
        cellViews[x, y] = null;
        ClearCell(x, y);
    }

    public void SetGroupSize(int x, int y, int size)
    {
        CellView cellView = cellViews[x, y];
        if (cellView == null)
            return;

        cellView.GroupSize = size;
        RefreshCell(x, y);
    }

    public int GetGroupSizeAt(int x, int y)
    {
        CellView cellView = cellViews[x, y];
        return cellView != null ? cellView.GroupSize : 0;
    }

    public bool IsFallingAt(int x, int y)
    {
        CellView cellView = cellViews[x, y];
        return cellView != null && cellView.IsFalling;
    }

    public bool TryGetCellFromScreenPosition(Vector2 screenPosition, out Vector2Int position)
    {
        position = default;
        if (boardTilemap == null || Camera.main == null)
            return false;

        Vector3 worldPosition = Camera.main.ScreenToWorldPoint(new Vector3(
            screenPosition.x,
            screenPosition.y,
            Mathf.Abs(Camera.main.transform.position.z - transform.position.z)));

        Vector3Int cellPosition = boardTilemap.WorldToCell(worldPosition);
        if (cellPosition.x < 0 || cellPosition.y < 0 || cellPosition.x >= width || cellPosition.y >= height)
            return false;

        position = new Vector2Int(cellPosition.x, cellPosition.y);
        return true;
    }

    public IEnumerator AnimateShuffle(IReadOnlyList<Vector2Int> movablePositions, IReadOnlyList<int> layout, float duration)
    {
        Dictionary<int, Queue<(CellView view, Vector2Int source)>> viewsByColor = new Dictionary<int, Queue<(CellView, Vector2Int)>>();
        List<(CellView view, int cellValue, Vector2Int source, Vector2Int target)> assignments = new List<(CellView, int, Vector2Int, Vector2Int)>(movablePositions.Count);

        foreach (Vector2Int position in movablePositions)
        {
            CellView cellView = cellViews[position.x, position.y];
            if (cellView == null)
                continue;

            if (!viewsByColor.TryGetValue(cellView.CellValue, out Queue<(CellView view, Vector2Int source)> colorViews))
            {
                colorViews = new Queue<(CellView, Vector2Int)>();
                viewsByColor.Add(cellView.CellValue, colorViews);
            }

            colorViews.Enqueue((cellView, position));
        }

        for (int index = 0; index < movablePositions.Count; index++)
        {
            int colorID = layout[index];
            if (!viewsByColor.TryGetValue(colorID, out Queue<(CellView view, Vector2Int source)> colorViews) || colorViews.Count == 0)
                throw new InvalidOperationException("Shuffle view mapping failed.");

            (CellView view, Vector2Int source) entry = colorViews.Dequeue();
            assignments.Add((entry.view, colorID, entry.source, movablePositions[index]));
        }

        foreach (Vector2Int position in movablePositions)
        {
            cellViews[position.x, position.y] = null;
            ClearCell(position.x, position.y);
        }

        foreach ((CellView view, int cellValue, Vector2Int source, Vector2Int target) assignment in assignments)
        {
            assignment.view.CellValue = assignment.cellValue;
            assignment.view.GroupSize = 1;
            cellViews[assignment.target.x, assignment.target.y] = assignment.view;

            RefreshCell(assignment.target.x, assignment.target.y);
            SetCellOffset(
                assignment.target.x,
                assignment.target.y,
                GridToLocal(assignment.source.x, assignment.source.y) - GridToLocal(assignment.target.x, assignment.target.y));
        }

        float elapsed = 0f;
        float animationDuration = Mathf.Max(0.01f, duration);

        while (elapsed < animationDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / animationDuration);
            float easedT = t * t * (3f - (2f * t));

            foreach ((CellView view, int cellValue, Vector2Int source, Vector2Int target) assignment in assignments)
            {
                Vector3 startOffset = GridToLocal(assignment.source.x, assignment.source.y) - GridToLocal(assignment.target.x, assignment.target.y);
                SetCellOffset(assignment.target.x, assignment.target.y, Vector3.Lerp(startOffset, Vector3.zero, easedT));
            }

            yield return null;
        }

        foreach ((CellView view, int cellValue, Vector2Int source, Vector2Int target) assignment in assignments)
            SetCellOffset(assignment.target.x, assignment.target.y, Vector3.zero);
    }

    public void Clear()
    {
        if (cellViews == null)
            return;

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                CellView cellView = cellViews[x, y];
                if (cellView == null)
                    continue;

                StopCellFall(cellView, x, y, false);
                cellViews[x, y] = null;
            }
        }

        activeFallCount = 0;
        boardTilemap.ClearAllTiles();
    }

    void EnsureVisualSources()
    {
        if (blockConfig == null)
            throw new InvalidOperationException("BoardVisualizer requires a BlockConfig asset.");
    }

    void EnsureTilemapInfrastructure()
    {
        if (gridRoot == null)
            gridRoot = GetComponent<Grid>();

        if (gridRoot == null)
            gridRoot = gameObject.AddComponent<Grid>();

        if (boardTilemap == null)
        {
            Transform existingChild = transform.Find("BoardTilemap");
            GameObject tilemapObject = existingChild != null ? existingChild.gameObject : new GameObject("BoardTilemap");
            tilemapObject.transform.SetParent(transform, false);

            boardTilemap = tilemapObject.GetComponent<Tilemap>();
            if (boardTilemap == null)
                boardTilemap = tilemapObject.AddComponent<Tilemap>();

            boardTilemapRenderer = tilemapObject.GetComponent<TilemapRenderer>();
            if (boardTilemapRenderer == null)
                boardTilemapRenderer = tilemapObject.AddComponent<TilemapRenderer>();
        }

        if (boardTilemapRenderer == null)
            boardTilemapRenderer = boardTilemap.GetComponent<TilemapRenderer>();

        boardTilemap.transform.localPosition = new Vector3(-cellStep * 0.5f, -cellStep * 0.5f, 0f);
        boardTilemapRenderer.mode = TilemapRenderer.Mode.Individual;
        boardTilemapRenderer.sortOrder = TilemapRenderer.SortOrder.BottomLeft;
    }

    void ConfigureGrid()
    {
        gridRoot.cellSize = new Vector3(cellStep, cellStep, 1f);
    }

    void RefreshCell(int x, int y)
    {
        CellView cellView = cellViews[x, y];
        if (cellView == null)
        {
            ClearCell(x, y);
            return;
        }

        Sprite sprite = GetSpriteForCell(cellView);
        if (sprite == null)
        {
            ClearCell(x, y);
            return;
        }

        Vector3Int tilePosition = new Vector3Int(x, y, 0);
        boardTilemap.SetTile(tilePosition, GetTile(sprite));
        boardTilemap.SetTileFlags(tilePosition, TileFlags.None);
        if (!cellView.IsFalling)
            boardTilemap.SetTransformMatrix(tilePosition, Matrix4x4.identity);
    }

    void ClearCell(int x, int y)
    {
        Vector3Int tilePosition = new Vector3Int(x, y, 0);
        boardTilemap.SetTransformMatrix(tilePosition, Matrix4x4.identity);
        boardTilemap.SetTile(tilePosition, null);
    }

    void StartCellFall(CellView cellView, int x, int y, Vector3 initialOffset)
    {
        StopCellFall(cellView, x, y, true);

        if (initialOffset.sqrMagnitude <= 0.0001f)
        {
            SetCellOffset(x, y, Vector3.zero);
            return;
        }

        cellView.IsFalling = true;
        activeFallCount++;
        cellView.FallRoutine = StartCoroutine(FallRoutine(cellView, x, y, initialOffset));
    }

    IEnumerator FallRoutine(CellView cellView, int x, int y, Vector3 initialOffset)
    {
        Vector3 currentOffset = initialOffset;
        float speed = fallStartSpeed;
        float remainingDistance = Mathf.Max(0f, initialOffset.magnitude);
        Vector3 direction = remainingDistance > 0f ? initialOffset.normalized : Vector3.zero;

        SetCellOffset(x, y, initialOffset);

        while (remainingDistance > 0f)
        {
            speed += fallAcceleration * Time.deltaTime;
            float step = Mathf.Min(remainingDistance, speed * Time.deltaTime);
            remainingDistance -= step;
            currentOffset -= direction * step;
            SetCellOffset(x, y, currentOffset);
            yield return null;
        }

        cellView.FallRoutine = null;
        cellView.IsFalling = false;
        SetCellOffset(x, y, Vector3.zero);

        activeFallCount = Mathf.Max(0, activeFallCount - 1);
        if (activeFallCount == 0)
            allFallsCompletedHandler?.Invoke();
    }

    void StopCellFall(CellView cellView, int x, int y, bool resetTransform)
    {
        if (cellView == null)
            return;

        if (cellView.FallRoutine != null)
        {
            StopCoroutine(cellView.FallRoutine);
            cellView.FallRoutine = null;
            activeFallCount = Mathf.Max(0, activeFallCount - 1);
        }

        cellView.IsFalling = false;
        if (resetTransform)
            SetCellOffset(x, y, Vector3.zero);
    }

    void SetCellOffset(int x, int y, Vector3 offset)
    {
        boardTilemap.SetTransformMatrix(new Vector3Int(x, y, 0), Matrix4x4.TRS(offset, Quaternion.identity, Vector3.one));
    }

    Sprite GetSpriteForCell(CellView cellView)
    {
        if (IsBox(cellView.CellValue))
            return cellView.BoxHealth >= 2 ? intactBoxSprite : damagedBoxSprite;

        if (cellView.CellValue < 0 || cellView.CellValue >= blockConfig.colors.Length)
            return null;

        ColorSpriteSet set = blockConfig.colors[cellView.CellValue];
        if (cellView.GroupSize >= blockConfig.C)
            return set.iconC;

        if (cellView.GroupSize >= blockConfig.B)
            return set.iconB;

        if (cellView.GroupSize >= blockConfig.A)
            return set.iconA;

        return set.normal;
    }

    Tile GetTile(Sprite sprite)
    {
        if (tileCache.TryGetValue(sprite, out Tile tile))  //tile cache, her seferinde yeni tile üretmiyor
            return tile;

        tile = ScriptableObject.CreateInstance<Tile>();
        tile.sprite = sprite;
        tile.colliderType = Tile.ColliderType.None;
        tileCache.Add(sprite, tile);
        return tile;
    }

    bool IsBox(int cellValue)
    {
        return cellValue >= colorCount;
    }

    int GetBoxHealth(int cellValue)
    {
        return cellValue == colorCount + 1 ? 2 : 1;
    }

    Vector3 GridToLocal(float x, float y)
    {
        return new Vector3(x * cellStep, y * cellStep, 0f);
    }
}