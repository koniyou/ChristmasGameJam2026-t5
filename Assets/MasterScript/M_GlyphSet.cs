using UnityEngine;

// 文字ごとのプレハブは、元FBXの中心が離れたメッシュを中央揃えしたもの。
public sealed class M_GlyphSet : ScriptableObject
{
    public GameObject[] letters;
    public Material heckle, cheer, enemy;
    public bool Complete
    {
        get
        {
            if (!heckle || !cheer || !enemy || letters==null || letters.Length!=M_TextGP.Letters.Length) return false;
            foreach(GameObject item in letters) if(!item) return false;
            return true;
        }
    }

    public Transform CreateWord(string input, bool isCheer, bool incoming)
    {
        string text = M_TextGP.Normalize(input);
        if (!Complete || !M_TextGP.Valid(text)) return null;
        var obj = new GameObject("TextGP  " + text);
        Material mat = incoming ? enemy : isCheer ? cheer : heckle;
        float x=0;
        for(int i=0;i<text.Length;i++)
        {
            var part = Instantiate(letters[M_TextGP.Letters.IndexOf(text[i])], obj.transform, false);
            var renderer = part.GetComponentInChildren<MeshRenderer>();
            renderer.sharedMaterial = mat;
            float width = Mathf.Max(.2f,renderer.bounds.size.x);
            part.transform.localPosition = Vector3.right*(x+width*.5f);
            x += width + .095f;
        }
        for(int i=0;i<obj.transform.childCount;i++)
            obj.transform.GetChild(i).localPosition -= Vector3.right*((x-.095f)*.5f);
        return obj.transform;
    }
}
