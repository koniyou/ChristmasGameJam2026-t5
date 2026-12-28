using System;

// ゲームロジックを画面・入力・物理から独立させる。
public static class M_Rules
{
    public enum Section { Heckle, Fever, Cheer }
    public static Section Area(float fraction, float from, float to, float cheer)
    {
        if (fraction >= cheer) return Section.Cheer;
        return fraction >= from && fraction < to ? Section.Fever : Section.Heckle;
    }
    public static int Completed(float distance, float length, int laps) =>
        length <= 0 ? 0 : Math.Min(laps, Math.Max(0, (int)(distance / length)));
    public static float SafeStep(float gap,float desiredGap,float frontStep) =>
        Math.Max(0,gap+frontStep-desiredGap);
    public static int Score(float offset)
    {
        float e = Math.Abs(offset);
        return e <= .10f ? 25 : e <= .25f ? 20 : e <= .46f ? 15 : 0;
    }
    public static float VoiceCost(int length, int power, float perLetter, float powerCost) =>
        Math.Max(0, length * perLetter + power * .01f * powerCost);
    public static float Factor(bool cheer, int power, float maxBoost, float maxSlow)
    {
        float amount = Math.Min(100, Math.Max(1, power)) / 100f;
        return 1 + (cheer ? maxBoost : -maxSlow) * amount;
    }
}
