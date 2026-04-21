using UnityEngine;

[CreateAssetMenu(menuName = "Game/BlockConfig")]
public class BlockConfig : ScriptableObject
{
    public ColorSpriteSet[] colors;

    public int A = 5;
    public int B = 8;
    public int C = 10;
}