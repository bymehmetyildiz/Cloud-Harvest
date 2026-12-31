using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Köyün büyük onarımları (Ana Bina, Ev) bitince yapılan kutlama: köylüler sevinir, havai fişek atılır, mutluluk yükselir.
/// Sağlam binanın bacası sonra hep tüter. Hangi binalar olduğu Assets/Resources/JobBook içindeki "feasts" listesindedir.
/// </summary>
public class Feast : MonoBehaviour
{
    JobBook book;
    readonly Dictionary<JobBook.Party, ParticleSystem> smokes = new Dictionary<JobBook.Party, ParticleSystem>();
    float nextLook;

    public static Feast Create(VillageJobs jobs)
    {
        var f = jobs.gameObject.AddComponent<Feast>();
        f.book = jobs.Book;
        RepairSite.Repaired += f.Finished;
        return f;
    }

    void OnDestroy() => RepairSite.Repaired -= Finished;

    void Finished(RepairSite site)
    {
        JobBook.Party p = Array.Find(book.feasts, x => x.site == site.Whole);
        if (p != null) StartCoroutine(Celebrate(p));
    }

    IEnumerator Celebrate(JobBook.Party p)
    {
        if (VillageNeeds.Instance) VillageNeeds.Instance.Please(p.mood);
        if (TradeSystem.Instance) TradeSystem.Instance.UI.Toast(p.news);
        for (int i = 0; i < p.rockets; i++)
        {
            Vector3 at = p.skyAt + new Vector3(UnityEngine.Random.Range(-1f, 1f) * p.spread, UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(-0.5f, 0.5f) * p.spread);
            if (p.firework) PlayerGathering.Effect(p.firework, at, p.fireworkScale);
            // Köylüler hep birden değil, dalga dalga sevinir
            if (i % 3 == 0 && TradeSystem.Instance)
                foreach (Villager v in TradeSystem.Instance.Folk)
                    if (v && !v.Carried && !v.Held && !v.Riding) v.Gesture(Villager.Cheer);
            yield return new WaitForSeconds(UnityEngine.Random.Range(0.35f, 0.7f));
        }
    }

    void Update()
    {
        if (Time.time < nextLook) return;
        nextLook = Time.time + 1;
        foreach (JobBook.Party p in book.feasts)
            if (p.smoke && !smokes.ContainsKey(p) && TradeSystem.Fixed(p.site))
                (smokes[p] = Instantiate(p.smoke, p.smokeAt, p.smoke.transform.rotation, transform)).Play();
    }
}
