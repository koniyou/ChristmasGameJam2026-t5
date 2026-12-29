using UnityEngine;

// M_Game を上書きせずに、ビルドにも同じ Sprite 参照を含める。
public sealed class M_RelaySprites : ScriptableObject
{
    public Sprite first, second;
    [Tooltip("設定すると下のPNGより優先します")]
    public Sprite third, fourth;
    public Sprite reticle;
    public Texture2D thirdPng, fourthPng;
    private Sprite runtimeThird, runtimeFourth;

    // Hiroki の PNG は通常テクスチャ。インポート設定を変えずに1回だけ Sprite 化。
    private static Sprite Resolve(Sprite assigned, Texture2D png, ref Sprite cached)
    {
        if (assigned) return assigned;
        if (!png) return null;
        if (!cached)
        {
            cached = Sprite.Create(png, new Rect(0, 0, png.width, png.height),
                new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            cached.name = png.name;
            cached.hideFlags = HideFlags.DontSave;
        }
        return cached;
    }

    private void OnDisable()
    {
        Release(runtimeThird);
        Release(runtimeFourth);
        runtimeThird = runtimeFourth = null;
    }

    private static void Release(Sprite sprite)
    {
        if (!sprite) return;
        if (Application.isPlaying) Destroy(sprite);
        else DestroyImmediate(sprite);
    }

    public Sprite ForRank(int rank)
    {
        if (rank == 2) return second;
        if (rank == 3) return Resolve(third, thirdPng, ref runtimeThird);
        if (rank == 4) return Resolve(fourth, fourthPng, ref runtimeFourth);
        return first;
    }
}
