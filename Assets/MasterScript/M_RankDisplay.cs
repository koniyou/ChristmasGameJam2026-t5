using UnityEngine;
using UnityEngine.UI;

// 順位計算とは独立した演出。周回や使用画像が同じかどうかは判定に使わない。
internal sealed class M_RankDisplay
{
    private readonly Image image;
    private readonly RectTransform rect;
    private readonly Vector3 scale;
    private readonly Quaternion rotation;
    private readonly M_RelaySprites art;
    private int target;
    private float turn = 1f, direction;

    public M_RankDisplay(Image image, M_RelaySprites art)
    {
        this.image = image;
        this.art = art;
        image.preserveAspect = true;
        image.raycastTarget = false;
        rect = image.rectTransform;
        scale = rect.localScale;
        rotation = rect.localRotation;
    }

    public void Draw(int rank, float dt, float seconds)
    {
        if (rank != target)
        {
            if (target == 0) Show(rank);
            else if (turn >= 1f)
            {
                direction = rank < target ? 1f : -1f;
                turn = 0f;
            }
            // 連続した追い抜きでは今の角度を保ち、次に横を向く瞬間に最新順位へ。
            else if (turn >= .5f) turn -= .5f;
            target = rank;
        }
        if (turn >= 1f) return;

        float before = turn;
        turn = Mathf.Min(1f, turn + dt / Mathf.Max(.01f, seconds));
        if ((before < .25f && turn >= .25f) || (before < .75f && turn >= .75f))
            Show(target);
        if (turn >= 1f)
        {
            rect.localRotation = rotation;
            rect.localScale = scale;
            return;
        }

        // 縦軸の一回転を正射影。画面隅や左右分割でも裏面の文字が反転しない。
        float angle = turn * (2f * Mathf.PI);
        float width = Mathf.Abs(Mathf.Cos(angle));
        float pop = 1f + .13f * Mathf.Sin(turn * Mathf.PI);
        rect.localScale = new Vector3(scale.x * width * pop, scale.y * pop, scale.z);
        rect.localRotation = rotation * Quaternion.Euler(0, 0, direction * 10f * Mathf.Sin(angle));
    }

    private void Show(int rank)
    {
        image.sprite = art ? art.ForRank(rank) : null;
        image.enabled = image.sprite != null;
    }
}
