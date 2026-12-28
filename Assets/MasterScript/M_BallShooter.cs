// Taniguchi/BallShooter.cs をもとに、発射元と入力を外から受け取る版。
using System.Collections.Generic;
using UnityEngine;
using MasterRelay;

public sealed class M_BallShooter : MonoBehaviour
{
    [Header("発射設定")]
    public float spawnDistance = 1f;
    [Min(1)] public float shootPower = 90f;
    [Min(.01f)] public float sphereRadius = 1.7f;
    [Min(1)] public float rayLength = 150;
    [Range(0, .8f)] public float maxSlow = .30f, maxBoost = .25f;
    [Min(.05f)] public float seconds = 2.5f;
    private class Shot
    {
        public Transform obj;
        public M_TrackRunner target;
        public Vector3 end;
        public int power;
        public bool cheer;
        public float age;
    }
    private readonly List<Shot> balls = new List<Shot>();
    private M_LocalRelayManager relay;
    private M_RaceManager race;
    private void Awake()
    {
        relay = GetComponent<M_LocalRelayManager>();
        race = GetComponent<M_RaceManager>();
    }
    public void Shoot(string word, int power, Camera cam)
    {
        if (!race.Running || !cam || power < 1) return;
        Ray ray = cam.ViewportPointToRay(new Vector3(.5f,.5f,0));
        bool cheer = relay.voice.Cheer;
        M_TrackRunner target = null;
        float best = float.MaxValue;
        foreach (var r in race.Players)
        {
            if ((r == race.Runner) != cheer) continue;
            Vector3 delta = r.transform.position + Vector3.up * relay.targetHeight - ray.origin;
            float d = Vector3.Dot(delta, ray.direction);
            if (d <= 0 || d > rayLength) continue;
            float miss = (delta - d * ray.direction).magnitude;
            if (miss > sphereRadius || miss >= best) continue;
            best = miss;
            target = r;
        }
        Vector3 spawnPosition = ray.origin + ray.direction * spawnDistance;
        var go = new GameObject("Word " + word, typeof(MeshRenderer), typeof(TextMesh));
        go.transform.position = spawnPosition;
        go.transform.rotation = cam.transform.rotation;
        var tm = go.GetComponent<TextMesh>();
        tm.font = relay.HudFont;
        tm.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        tm.text = word; tm.fontSize = 68; tm.characterSize = .015f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = cheer ? new Color(.14f, 1, .61f) : new Color(1f,.25f,.08f);
        balls.Add(new Shot { obj = go.transform, target = target, end = ray.GetPoint(rayLength),
            power = power, cheer = cheer });
    }
    private void Update()
    {
        for (int i = balls.Count - 1; i >= 0; --i)
        {
            var s = balls[i];
            s.age += Time.deltaTime;
            Vector3 goal = s.target ? s.target.transform.position + Vector3.up * relay.targetHeight : s.end;
            s.obj.position = Vector3.MoveTowards(s.obj.position,goal,shootPower * Time.deltaTime);
            s.obj.rotation = relay.supportCamera.transform.rotation;
            s.obj.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(s.obj.position,relay.supportCamera.transform.position) * .15f,.12f,6f);
            bool arrived = (goal-s.obj.position).sqrMagnitude < .02f;
            if (!arrived && s.age < 3f) continue;
            if (arrived && s.target && race.Running)
            {
                s.target.SetEffect(M_Rules.Factor(s.cheer,s.power,maxBoost,maxSlow), seconds);
                relay.Hit(s.target, s.cheer);
            }
            Destroy(s.obj.gameObject);
            balls.RemoveAt(i);
        }
    }
    public void Clear()
    {
        foreach (var s in balls) if (s.obj) Destroy(s.obj.gameObject);
        balls.Clear();
    }
}
