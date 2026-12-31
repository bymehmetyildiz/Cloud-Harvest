using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Panodan tutulan bakım ustası: barı dolan trenin istasyonuna yürür, cıvatalarını sıkar ve ücretini alır.
/// Köy mutsuzken, para yokken ya da adaya köprüyle varılamıyorsa bakım yine oyuncuya kalır.
/// </summary>
public class TrainKeeper : MonoBehaviour
{
    /// <summary>İşçisi olan trenin barı buraya gelince, dolmasını beklemeden yola çıkar.</summary>
    const float Soon = 0.8f;
    /// <summary>Anahtarın bir çevrilişi (sn); çalışma animasyonundaki inişlere denk gelir.</summary>
    const float TurnTime = 0.63f;
    const float Hurry = 1.2f;
    const int FarWalk = 60000, CellsPerFrame = 250;

    static TrainKeeper instance;

    /// <summary>Bu hattın treniyle usta mı ilgileniyor? Öyleyse oyuncu çağrılmaz.</summary>
    public static bool Minds(TradeLine line) => instance && (instance.at == line || !VillageNeeds.Low && instance.CanPay && !instance.cut.Contains(line));

    VillageHelpers.Hand hand;
    Villager v;
    TradeLine at;
    readonly HashSet<TradeLine> cut = new HashSet<TradeLine>();

    static TradeSystem Trade => TradeSystem.Instance;
    bool CanPay => Trade.Coins >= hand.plan.wage;

    public void Begin(VillageHelpers.Hand h, Transform board)
    {
        instance = this;
        hand = h;
        RepairSite.Repaired += Reopen;
        StartCoroutine(Serve(board));
    }

    void OnDestroy()
    {
        RepairSite.Repaired -= Reopen;
        if (instance == this) instance = null;
    }

    /// <summary>Yeni bir köprü kapalı adalara yol açmış olabilir.</summary>
    void Reopen(RepairSite site) => cut.Clear();

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    bool Wants(TradeLine l) => l.Train && !l.Raided && !cut.Contains(l) && (l.Train.Due || l.Hired && l.Train.Wear >= Soon);

    /// <summary>Sıradaki tren: önce duranların en yakını, yoksa en yorgunu.</summary>
    TradeLine Next()
    {
        TradeLine best = null;
        float least = float.MaxValue;
        foreach (TradeLine l in Trade.lines)
        {
            if (!Wants(l)) continue;
            float cost = l.Train.Due ? Flat(l.CareStand, v.transform.position) : 10000 - l.Train.Wear;
            if (cost < least) { least = cost; best = l; }
        }
        return best;
    }

    bool Idle => VillageNeeds.Low || hand.unpaid;

    void Update()
    {
        if (hand != null) hand.unpaid = !CanPay && Trade.lines.Exists(l => l.Train && l.Train.Due);
    }

    IEnumerator Serve(Transform board)
    {
        while (!Trade || !Trade.lines.Exists(l => l.Train)) yield return null;
        WalkPaths.Nearest(hand.plan.rest, 3, out Vector3 rest);
        Vector3 start = rest;
        if (board) WalkPaths.Nearest(board.position + board.forward * 1.2f + board.right * 1.1f, 2, out start);
        v = hand.villager = Trade.Arrive(hand.plan.villager, start);
        v.reach = FarWalk;
        yield return new WaitForSeconds(2);
        float sulk = 0;
        while (true)
        {
            TradeLine l = Idle ? null : Next();
            if (l) { yield return Visit(l); continue; }
            if (Flat(v.transform.position, rest) > 0.4f)
            {
                bool way = true;
                yield return Walk(rest, () => !Idle && Next(), found => way = found);
                if (way) continue;
            }
            if (Villager.Player && Flat(Villager.Player.position, v.transform.position) < 5) v.Glance(Villager.Player.position);
            if (Idle && Time.time > sulk) { sulk = Time.time + 9; v.Gesture(Villager.Wave); }
            yield return null;
        }
    }

    /// <summary>Yolu önce arar; varsa yürür. leave doğru olursa yarıda bırakır.</summary>
    IEnumerator Walk(Vector3 to, Func<bool> leave, Action<bool> found)
    {
        bool way = false;
        yield return v.Seek(to, CellsPerFrame, ok => way = ok);
        found(way);
        if (!way) yield break;
        bool there = false;
        IEnumerator Run() { yield return v.Go(to, Hurry); there = true; }
        StartCoroutine(Run());
        while (!there)
        {
            if (leave()) v.Halt();
            yield return null;
        }
    }

    IEnumerator Visit(TradeLine l)
    {
        bool way = true;
        // Yolda baskın çıkarsa, oyuncu önce davranırsa ya da başka bir tren durursa vazgeçer
        bool Leave() => Idle || !Wants(l) || !l.Train.Due && Trade.lines.Exists(o => o != l && Wants(o) && o.Train.Due);
        yield return Walk(l.CareStand, Leave, found => way = found);
        if (!way)
        {
            cut.Add(l);
            if (l.Train.Due) Trade.UI.Toast(l.Plan.title + " trenine usta yürüyemiyor.\nBakımı sana kalıyor.");
            yield break;
        }
        if (Flat(v.transform.position, l.CareStand) > 0.4f) yield break;
        Transform loco = l.Train.Loco;
        while (!Leave() && !l.Train.Due)
        {
            if (!l.Train.Moving) v.Glance(loco.position);
            else if (Villager.Player && Flat(Villager.Player.position, v.transform.position) < 5) v.Glance(Villager.Player.position);
            yield return null;
        }
        if (Leave()) yield break;

        at = l;
        yield return v.Face(loco.position);
        v.Work(true);
        float next = 0.55f;
        bool mine = false;
        while (l.Train.Due && !l.Raided)
        {
            if (!v.Held) next -= Time.deltaTime;
            if (next <= 0)
            {
                next += TurnTime;
                l.Train.Turn();
                mine = !l.Train.Due;
                Vector3 bolt = Vector3.MoveTowards(v.transform.position, new Vector3(loco.position.x, v.transform.position.y, loco.position.z), 0.5f);
                PlayerGathering.Effect(Trade.Dust, mine ? l.Train.Heart + Vector3.up * 0.5f : bolt + Vector3.up * 0.35f, mine ? 0.7f : 0.18f);
            }
            yield return null;
        }
        v.Work(false);
        at = null;
        if (!mine) yield break;
        Trade.Pay(hand.plan.wage);
        v.Gesture(Villager.Cheer);
        yield return new WaitForSeconds(1.8f);
    }
}
