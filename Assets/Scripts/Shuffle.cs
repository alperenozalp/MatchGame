using System.Collections.Generic;
using System;
using UnityEngine;

public static class Shuffle
{
	public static bool TryCreatePlayableLayout(
		IReadOnlyList<int> movableCells,
		IReadOnlyList<Vector2Int> movablePositions,
		System.Random random,
		out List<int> layout)
	{
		layout = null;

		if (movableCells == null || movablePositions == null || random == null)
			return false;

		if (movableCells.Count != movablePositions.Count || movableCells.Count < 2)
			return false;

		if (!TryFindAdjacentPairIndices(movablePositions, random, out int firstIndex, out int secondIndex))
			return false;

		Dictionary<int, int> cellsByColor = CountBlocksByColor(movableCells);
		if (!TryTakePlayableColor(cellsByColor, random, out int playableColor))
			return false;

		layout = new List<int>(new int[movableCells.Count]);
		bool[] occupiedIndices = new bool[movableCells.Count];
		layout[firstIndex] = playableColor;
		layout[secondIndex] = playableColor;
		occupiedIndices[firstIndex] = true;
		occupiedIndices[secondIndex] = true;

		List<int> remainingCells = CollectRemainingBlocks(movableCells, playableColor, 2);
		ShuffleList(remainingCells, random);

		int remainingCellIndex = 0;
		for (int index = 0; index < layout.Count; index++)
		{
			if (occupiedIndices[index])
				continue;

			layout[index] = remainingCells[remainingCellIndex];
			remainingCellIndex++;
		}

		return true;
	}

	static Dictionary<int, int> CountBlocksByColor(IReadOnlyList<int> movableCells)
	{
		Dictionary<int, int> blocksByColor = new Dictionary<int, int>();

		foreach (int cellValue in movableCells)
		{
			blocksByColor.TryGetValue(cellValue, out int currentCount);
			blocksByColor[cellValue] = currentCount + 1;
		}

		return blocksByColor;
	}

	static bool TryFindAdjacentPairIndices(IReadOnlyList<Vector2Int> movablePositions, System.Random random, out int firstIndex, out int secondIndex)
	{
		Dictionary<Vector2Int, int> positionsByIndex = new Dictionary<Vector2Int, int>(movablePositions.Count);
		for (int index = 0; index < movablePositions.Count; index++)
			positionsByIndex[movablePositions[index]] = index;

		List<int> shuffledIndices = new List<int>(movablePositions.Count);
		for (int index = 0; index < movablePositions.Count; index++)
			shuffledIndices.Add(index);

		ShuffleList(shuffledIndices, random);

		Vector2Int[] directions = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
		foreach (int index in shuffledIndices)
		{
			Vector2Int position = movablePositions[index];
			foreach (Vector2Int direction in directions)
			{
				Vector2Int neighbor = position + direction;
				if (!positionsByIndex.TryGetValue(neighbor, out int neighborIndex))
					continue;

				firstIndex = index;
				secondIndex = neighborIndex;
				return true;
			}
		}

		firstIndex = -1;
		secondIndex = -1;
		return false;
	}
	//sayısı 2den fazla olan renklerden rastgele birini seçiyor
	static bool TryTakePlayableColor(Dictionary<int, int> blocksByColor, System.Random random, out int playableColor)
	{
		List<int> playableColors = new List<int>();
		foreach (KeyValuePair<int, int> pair in blocksByColor)
		{
			if (pair.Value >= 2)
				playableColors.Add(pair.Key);
		}

		if (playableColors.Count == 0)
		{
			playableColor = -1;
			return false;
		}

		playableColor = playableColors[random.Next(0, playableColors.Count)];
		return true;
	}

	static List<int> CollectRemainingBlocks(IReadOnlyList<int> movableCells, int excludedColor, int excludedCount)
	{
		List<int> remainingBlocks = new List<int>(movableCells.Count - excludedCount);
		int skippedCount = 0;

		foreach (int cellValue in movableCells)
		{
			if (cellValue == excludedColor && skippedCount < excludedCount)
			{
				skippedCount++;
				continue;
			}

			remainingBlocks.Add(cellValue);
		}

		return remainingBlocks;
	}

	static void ShuffleList<T>(List<T> list, System.Random random)
	{
		for (int index = list.Count - 1; index > 0; index--)
		{
			int swapIndex = random.Next(0, index + 1);
			(list[index], list[swapIndex]) = (list[swapIndex], list[index]);
		}
	}
}
