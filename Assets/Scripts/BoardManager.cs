using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(BoardVisualizer))]
public class BoardManager : MonoBehaviour 
{
    private const int EmptyCell = -1;
    private const int MaxColorCount = 6;
    private static readonly Rect RestartButtonRect = new Rect(16f, 16f, 120f, 34f);

    public int width = 10;
    public int height = 10;
    [Range(1, MaxColorCount)] public int colorCount = MaxColorCount;
    int DamagedBoxValue => colorCount;
    int FullBoxValue => colorCount + 1;

    [Header("Shuffle Feedback")]
    [SerializeField] private float shuffleDuration = 0.45f;

    [Header("Box Obstacle")]
    [SerializeField] [Range(0f, 1f)] private float initialBoxSpawnChance = 0f;
    [SerializeField] [Range(0f, 1f)] private float refillBoxSpawnChance = 0f;

    [Header("Performance")]
    [SerializeField] private BoardVisualizer visualizer;

    private int[,] grid;
    public bool HasPlayableMove { get; private set; }

    private System.Random gameplayRandom;
    private bool isShuffling;
    private bool showNoMovesMessage;
    private GUIStyle noMovesStyle;
    private GUIStyle restartButtonStyle;

    private static readonly Vector2Int[] Directions ={Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right};  
    public float CellStep => visualizer != null ? visualizer.CellStep : 1f;

    void Awake()
    {
        if (visualizer == null)
            visualizer = GetComponent<BoardVisualizer>();
    }

    void Start()
    {
        ConfigureFrameRate();
        InitializeRandom();
        CreateBoard();
        HandleBoardSettled();
    }

    void Update()
    {
        if (!TryGetPointerDownPosition(out Vector2 screenPosition))
            return;

        if (IsPointerOverRestartButton(screenPosition))
            return;

        if (!visualizer.TryGetCellFromScreenPosition(screenPosition, out Vector2Int position))
            return;

        OnCellClicked(position);
    }

    void ConfigureFrameRate()
    {
        QualitySettings.vSyncCount = 1;
        Application.targetFrameRate = 60;
    }

    void InitializeRandom()
    {
        gameplayRandom = new System.Random();
    }

    void CreateBoard()
    {
        grid = new int[width, height];
        visualizer.Initialize(width, height, colorCount, HandleBoardSettled);

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                SpawnRandomCell(x, y, false, 0, initialBoxSpawnChance);
            }
        }
    }
    
    void SpawnRandomCell(int x, int y, bool animateFall, int spawnIndex, float boxSpawnChance)
    {
        int cellValue = CreateRandomCellValue(boxSpawnChance);
        SpawnCell(x, y, cellValue, animateFall, spawnIndex);
    }

    int CreateRandomCellValue(float boxSpawnChance)
    {
        if (visualizer.CanSpawnBoxes && gameplayRandom.NextDouble() < boxSpawnChance)
            return FullBoxValue;

        return gameplayRandom.Next(0, colorCount);
    }

    void SpawnCell(int x, int y, int cellValue, bool animateFall, int spawnIndex)
    {
        grid[x, y] = cellValue;
        visualizer.SpawnCell(x, y, cellValue, animateFall, spawnIndex);
    }

    void OnCellClicked(Vector2Int position)
    {
        if (isShuffling)
            return;

        if (!IsInsideBoard(position) || visualizer.IsFallingAt(position.x, position.y))
            return;

        int clickedCell = grid[position.x, position.y];
        if (!IsBlock(clickedCell))
            return;

        if (visualizer.GetGroupSizeAt(position.x, position.y) < 2)
            return;

        List<Vector2Int> group = GetGroup(position.x, position.y, clickedCell, new bool[width, height]);

        StartCoroutine(BlastGroup(group));
    }

    IEnumerator BlastGroup(List<Vector2Int> group)
    {
        //blast olan column aralığını belirlemek için
        int min_x = width - 1;
        int max_x = 0;

        HashSet<Vector2Int> adjacentBoxes = GetAdjacentBoxes(group);

        foreach (Vector2Int position in group)
        {
            if (position.x <= min_x)
                min_x = position.x;

            if (position.x > max_x)
                max_x = position.x;

            RemoveCell(position.x, position.y);
        }

        foreach (Vector2Int position in adjacentBoxes)
        {
            int cellValue = grid[position.x, position.y];
            if (!IsBox(cellValue))
                continue;

            int damagedCellValue = DamageBoxCell(cellValue);
            if (!IsEmpty(damagedCellValue))
            {
                grid[position.x, position.y] = damagedCellValue;
                visualizer.UpdateBoxHealth(position.x, position.y, GetBoxHealth(damagedCellValue));

                continue;
            }

            if (position.x <= min_x)
                min_x = position.x;

            if (position.x > max_x)
                max_x = position.x;

            RemoveCell(position.x, position.y);
        }

        yield return new WaitForSeconds(0.1f);

        ApplyGravity(min_x, max_x);

        if (!visualizer.HasActiveAnimations) // blockların şekli erkenden değişmesin diye
            HandleBoardSettled();
    }

    void ApplyGravity(int min_x,int max_x)
    {
        for (int x = min_x; x < max_x+1; x++)
        {
            int segmentStart = 0;

            for (int y = 0; y <= height; y++)
            {
                bool isBoundary = y == height || IsBox(grid[x,y]);
                if (!isBoundary) 
                    continue;
            //sınır görene kadar devam ediyor
            //sınır gördüğünde (box veya height) o aralıktaki hücreler için collapse ediyor

                CollapseColumnSegment(x, segmentStart, y - 1, y == height);
                segmentStart = y + 1;
            }
        }
    }

    void CollapseColumnSegment(int x, int startY, int endY, bool canSpawn)
    {
        if (startY > endY)
            return;

        int writeY = startY;

        for (int y = startY; y <= endY; y++)
        {
            int cellValue = grid[x, y];
            if (IsEmpty(cellValue))
                continue;

            if (writeY != y)
            {
                grid[x, writeY] = cellValue;
                grid[x, y] = EmptyCell;
                visualizer.MoveCell(x, y, x, writeY);
            }

            writeY++;
        }

        for (int y = writeY; y <= endY; y++)
            grid[x, y] = EmptyCell;

        if (!canSpawn)
            return;

        int spawnIndex = 0;
        for (int y = writeY; y <= endY; y++)
        {
            SpawnRandomCell(x, y, true, spawnIndex, refillBoxSpawnChance);
            spawnIndex++;
        }
    }

    void HandleBoardSettled()
    {
        UpdateAllGroups();

        if (!HasPlayableMove)
            ResolveDeadlock();
    }

    void ResolveDeadlock()
    {
        if (isShuffling)
            return;

        StartCoroutine(ResolveDeadlockRoutine());
    }

    IEnumerator ResolveDeadlockRoutine()
    {
        List<Vector2Int> movablePositions;
        List<int> layout;

        
        if (!TryBuildShuffleLayout(out List<int> movableCells, out movablePositions, out layout))
        {
            Debug.LogWarning("Shuffle could not create a playable layout.");
            yield break;
        }

        isShuffling = true;
        showNoMovesMessage = true;

        yield return new WaitForSeconds(1f);
        showNoMovesMessage = false;

        yield return StartCoroutine(visualizer.AnimateShuffle(movablePositions, layout, shuffleDuration));

        for (int index = 0; index < movablePositions.Count; index++)
        {
            Vector2Int position = movablePositions[index];
            grid[position.x, position.y] = layout[index];
        }

        isShuffling = false;
        UpdateAllGroups();
    }

    bool TryBuildShuffleLayout(out List<int> movableBlocks, out List<Vector2Int> movablePositions, out List<int> layout)
    {
        movableBlocks = new List<int>();
        movablePositions = new List<Vector2Int>();
        layout = null;

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                int cellValue = grid[x, y];
                //blocklar sabit olduğu için shuffle'a dahil edilmiyor, 
                //ayrıca blocklar kendi arasında shufflelanıyo, 
                //yani boş hücrelere block gelmiyor.
                if (!IsBlock(cellValue))
                    continue;

                movableBlocks.Add(cellValue);
                movablePositions.Add(new Vector2Int(x, y));
            }
        }

        if (!Shuffle.TryCreatePlayableLayout(movableBlocks, movablePositions, gameplayRandom, out layout))
            return false;

        return true;
    }

 void UpdateAllGroups() 
    {
        bool[,] visited = new bool[width, height];
        HasPlayableMove = false;

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                visualizer.SetGroupSize(x, y, 1);

                if (IsEmpty(grid[x, y]))
                {
                    visited[x, y] = true;
                    continue;
                }

                if (!IsBlock(grid[x, y]) || visualizer.IsFallingAt(x, y))
                    visited[x, y] = true;
            }
        }

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                if (visited[x, y])
                    continue;

                List<Vector2Int> group = GetGroup(x, y, grid[x, y], visited);

                if (group.Count >= 2)
                    HasPlayableMove = true;

                foreach (Vector2Int position in group)
                    visualizer.SetGroupSize(position.x, position.y, group.Count);
            }
        }
    }

    List<Vector2Int> GetGroup(int startX, int startY, int colorID, bool[,] visited)
    {
        List<Vector2Int> group = new List<Vector2Int>();
        if (IsEmpty(grid[startX, startY]) || !IsBlock(grid[startX, startY]))
            return group;

        if (visualizer.IsFallingAt(startX, startY))
            return group;

        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        queue.Enqueue(new Vector2Int(startX, startY));
        visited[startX, startY] = true;

        //bfs
        while (queue.Count > 0)
        {
            Vector2Int pos = queue.Dequeue();
            group.Add(pos);

            foreach (Vector2Int dir in Directions)
            {   
                int nx = pos.x + dir.x;
                int ny = pos.y + dir.y;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                    continue;

                if (visited[nx, ny])
                    continue;

                int neighborValue = grid[nx, ny];
                if (IsEmpty(neighborValue) || !IsBlock(neighborValue))
                    continue;

                if (visualizer.IsFallingAt(nx, ny))
                    continue;

                if (neighborValue != colorID)
                    continue;

                visited[nx, ny] = true;
                queue.Enqueue(new Vector2Int(nx, ny));
            }
        }

        return group;
    }

    //blast ile connected olan boxlar
    HashSet<Vector2Int> GetAdjacentBoxes(List<Vector2Int> group)
    {
        //aynı box'ı tekrar eklememek gerekir
        HashSet<Vector2Int> adjacentBoxes = new HashSet<Vector2Int>();

        foreach (Vector2Int blockPosition in group)
        {
            foreach (Vector2Int direction in Directions)
            {
                int nx = blockPosition.x + direction.x;
                int ny = blockPosition.y + direction.y;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                    continue;

                if (IsBox(grid[nx, ny]))
                    adjacentBoxes.Add(new Vector2Int(nx, ny));
            }
        }

        return adjacentBoxes;
    }

    void OnGUI()
    {
        DrawRestartButton();

        if (!showNoMovesMessage)
            return;

        if (noMovesStyle == null)
        {
            noMovesStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 42,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.black }
            };
        }

        Rect rect = new Rect(0f, 0f, Screen.width, Screen.height * 0.35f);
        GUI.Label(rect, "NO MOVES", noMovesStyle);
    }

    void DrawRestartButton()
    {
        if (restartButtonStyle == null)
        {
            restartButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }

        if (GUI.Button(RestartButtonRect, "Restart", restartButtonStyle))
            RestartBoard();
    }

    void RestartBoard()
    {
        StopAllCoroutines();
        visualizer.Clear();
        grid = null;
        isShuffling = false;
        showNoMovesMessage = false;

        InitializeRandom();
        CreateBoard();

        CameraController cameraController = FindFirstObjectByType<CameraController>();
        if (cameraController != null)
            cameraController.RefreshCamera();

        HandleBoardSettled();
    }

    bool TryGetPointerDownPosition(out Vector2 screenPosition)
    {
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            screenPosition = Touchscreen.current.primaryTouch.position.ReadValue();
            return true;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            screenPosition = Mouse.current.position.ReadValue();
            return true;
        }

        screenPosition = default;
        return false;
    }

    bool IsPointerOverRestartButton(Vector2 screenPosition)
    {
        Vector2 guiPosition = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
        return RestartButtonRect.Contains(guiPosition);
    }

    void RemoveCell(int x, int y)
    {
        grid[x, y] = EmptyCell;
        visualizer.RemoveCell(x, y);
    }

    //yardımcı fonksiyonlar
    bool IsInsideBoard(Vector2Int position)
    {
        return position.x >= 0 && position.y >= 0 && position.x < width && position.y < height;
    }

    

    bool IsEmpty(int cellValue)
    {
        return cellValue == EmptyCell;
    }

    bool IsBlock(int cellValue)
    {
        return cellValue >= 0 && cellValue < colorCount;
    }

    bool IsBox(int cellValue)
    {
        return cellValue == DamagedBoxValue || cellValue == FullBoxValue;
    }

    int GetBoxHealth(int cellValue)
    {
        if (cellValue == FullBoxValue)
            return 2;

        if (cellValue == DamagedBoxValue)
            return 1;

        throw new InvalidOperationException("Cell does not contain a box.");
    }

    int DamageBoxCell(int cellValue)
    {
        if (cellValue == FullBoxValue)
            return DamagedBoxValue;

        if (cellValue == DamagedBoxValue)
            return EmptyCell;

        throw new InvalidOperationException("Cell does not contain a damageable box.");
    }
}