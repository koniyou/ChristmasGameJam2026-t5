using System;
using System.Text;
using UnityEngine;

// TextGP.fbx 内の名前。字形を確認した一覧（Text_ma は「負」、Text_sukosi は「少」）。
public static class M_TextGP
{
    public const string Letters = "！コケろんれーもしく負る○ねがばう少たけな給料泥棒";
    public static readonly string[] Nodes = {
        "Text_bikkuri","Text_ko_katakana","Text_ke_katakana","Text_ro","Text_nn",
        "Text_re","Text_nobasibou","Text_mo","Text_si","Text_ku","Text_ma","Text_ru",
        "Text_maru","Text_ne","Text_ga","Text_ba","Text_u","Text_sukosi","Text_ta","Text_ke","Text_na",
        "Text_kyu","Text_ryou","Text_doro","Text_bou"
    };
    public static readonly string[] DefaultWords = { "コケろ！", "給料泥棒！", "負けろ！", "もたもた！", "がんばるな！", "くねくねしろ！", "負けたな！", "もたもたしろ！" };
    public static readonly string[] DefaultCheers = { "がんばれー！", "もう少し！", "負けるな！", "コケるな！", "もう少しがんばれ！", "がんばれがんばれ！" };
    public static string Normalize(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        return input.Normalize(NormalizationForm.FormC).Replace(" ", "").Replace("　","")
            .Replace('!', '！').Replace('◯','○').Replace('〇','○');
    }
    public static string Missing(string word)
    {
        string missing = "";
        foreach (char c in Normalize(word))
            if (Letters.IndexOf(c)<0 && missing.IndexOf(c)<0) missing+=c;
        return missing;
    }
    public static bool Valid(string word) => Normalize(word).Length>0 && Missing(word).Length==0;
    public static int Find(string[] list, int from)
    {
        if (list==null || list.Length==0) return -1;
        for(int step=0;step<list.Length;step++)
        {
            int i=(Math.Max(0,from)+step)%list.Length;
            if(Valid(list[i])) return i;
        }
        return -1;
    }
}
