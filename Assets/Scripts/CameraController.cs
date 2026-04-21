using UnityEngine;

public class CameraController : MonoBehaviour
{
    [SerializeField] private BoardManager boardManager;
    [SerializeField] private int width = 8;
    [SerializeField] private int height = 8;
    private float cellSize = 1f;
    private float padding = 0.25f;
    private float zPosition = -10f;

    void Start()
    {
        RefreshCamera();
    }

    public void RefreshCamera()
    {
        if (boardManager == null)
            boardManager = FindFirstObjectByType<BoardManager>();

        if (boardManager != null)
        {
            width = boardManager.width;
            height = boardManager.height;
            cellSize = boardManager.CellStep;
        }

        Camera cam = Camera.main;
        if (cam == null)
            return;

        float safeCellSize = Mathf.Max(0.01f, cellSize);
        float gridWidth = Mathf.Max(1, width) * safeCellSize;
        float gridHeight = Mathf.Max(1, height) * safeCellSize;

        float sizeByHeight = gridHeight / 2f;
        float sizeByWidth = gridWidth / (2f * cam.aspect);

        cam.orthographicSize = Mathf.Max(sizeByHeight, sizeByWidth) + padding;

        float centerX = gridWidth * 0.5f - safeCellSize * 0.5f;
        float centerY = gridHeight * 0.5f - safeCellSize * 0.5f;

        cam.transform.position = new Vector3(centerX, centerY, zPosition);
    }

    void OnValidate()
    {
        width = Mathf.Max(1, width);
        height = Mathf.Max(1, height);
        cellSize = Mathf.Max(0.01f, cellSize);

        if (Application.isPlaying)
            RefreshCamera();
    }
}