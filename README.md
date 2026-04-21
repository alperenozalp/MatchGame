# 2Match – Blast Puzzle Game

A Toon Blast–style match-and-blast puzzle game built with **Unity (URP, 2D)**.

---

## Gameplay

- The board is a grid of colored blocks (default **10 × 10**).
- Tap/click any block that belongs to a group of **2 or more** same-colored adjacent blocks to blast the entire group.
- Blasted blocks disappear, the ones above fall down, and new blocks spawn from the top to fill the gaps.
- **Box obstacles** sit in cells and must be hit by an adjacent blast to take damage. Each box has two health states (intact → damaged → destroyed).
- If no playable move remains on the board, a **shuffle** is triggered automatically, rearranging blocks until at least one valid group exists.

---

## Block Icons

Blocks change their icon sprite based on the size of the group they belong to, giving the player a visual hint about how big a blast they can make.

| Threshold | Icon |
|-----------|------|
| < 5       | Normal |
| ≥ 5       | Icon A |
| ≥ 8       | Icon B |
| ≥ 10      | Icon C |

These thresholds are configured in the `BlockConfig` ScriptableObject (`Assets/Configs/BlockConfig.asset`).

---

## Project Structure

```
Assets/
├── Configs/
│   └── BlockConfig.asset        # Color count, icon thresholds
├── Scenes/
│   └── MainScene.unity
├── Scripts/
│   ├── BoardManager.cs          # Game logic (grid, blast, gravity, deadlock)
│   ├── BoardVisualizer.cs       # Tilemap rendering & fall animations
│   ├── BlockConfig.cs           # ScriptableObject definition
│   ├── ColorSpriteSet.cs        # Per-color sprite variants
│   ├── CameraController.cs      # Camera fit-to-board
│   └── Shuffle.cs               # Deadlock-resolution shuffle algorithm
└── Sprites/                     # Block & box sprites (6 colors × 4 variants)
```

---

## Configuration

All tunable parameters live on the **BoardManager** GameObject in `MainScene`:

| Parameter | Description |
|-----------|-------------|
| `Width / Height` | Board dimensions |
| `Color Count` | Active color count (1 – 6) |
| `Initial Box Spawn Chance` | Probability of a box spawning at game start (0 – 1) |
| `Refill Box Spawn Chance` | Probability of a box spawning when new blocks fall in (0 – 1) |
| `Shuffle Duration` | Length of the shuffle animation in seconds |

---

## Technical Notes

- **Tilemap rendering** is used instead of individual GameObjects for better performance.
- Tiles are cached in a `Dictionary<Sprite, Tile>` to avoid redundant allocations.
- Gravity works **per column segment**: box obstacles act as segment dividers, so each segment above/below a box collapses and refills independently.
- The shuffle algorithm guarantees at least one adjacent matching pair exists before play resumes.
- Target frame rate is locked to **60 FPS** with vSync enabled.

---

## Requirements

| Tool | Version |
|------|---------|
| Unity | 6000.x (URP) |
| Render Pipeline | Universal Render Pipeline (URP) |
| Input System | Unity Input System package |

---

## Running the Project

1. Open the project in Unity Hub.
2. Open `Assets/Scenes/MainScene.unity`.
3. Press **Play**.
4. Click any highlighted block group to blast it.
5. Press the **Restart** button (top-left corner) to reset the board at any time.
