using UnityEngine;

// M_Game を上書きせずに、ビルドにも同じ Sprite 参照を含める。
public sealed class M_RelaySprites : ScriptableObject
{
    public Sprite first, second;
    [Tooltip("未設定なら 1 位の画像で代用")]
    public Sprite third, fourth;
    public Sprite reticle;

    public Sprite ForRank(int rank)
    {
        if (rank == 2) return second;
        if (rank == 3 && third) return third;
        if (rank == 4 && fourth) return fourth;
        return first;
    }
}
