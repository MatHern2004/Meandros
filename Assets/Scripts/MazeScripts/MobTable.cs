using System.Collections.Generic;
using UnityEngine;

// A weighted list of mobs, create with Assets > Create > Meandros > Mob Table
// Chance of an entry = its weight/total weight, so weights 6 and 3 and 1 give (60%, 30%, 10%) chance of spawning each entry.
//Empty table = nothing
[CreateAssetMenu(menuName = "Meandros/Mob Table", fileName = "NewMobTable")]
public class MobTable : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public GameObject prefab;
        [Min(0f)] public float weight = 1f;
    }


    public List<Entry> entries = new List<Entry>();

    // Picks one mob prefab by weight (bull if the table is empty), pass a seeded random for repeatable results
    public GameObject Roll(System.Random rng)
    {
        float total = TotalWeight();
        if (total <= 0f) return null;

        double r = rng.NextDouble() * total;
        GameObject last = null;
        foreach (var e in entries)
        {
            if (e.prefab == null || e.weight <= 0f) continue;
            last = e.prefab;
            r -= e.weight;
            if (r <= 0.0) return e.prefab;
        }
        return last; // floating point safety net
    }

    float TotalWeight()
    {
        float total = 0f;
        foreach (var e in entries)
            if (e.prefab != null && e.weight > 0f) total += e.weight;
        return total;
    }

    /// Right-click the asset header > "Log Percentages" to see each mob's actual chance.
    [ContextMenu("Log Percentages")]
    void LogPercentages()
    {
        float total = TotalWeight();
        if (total <= 0f) { Debug.Log($"{name}: empty, spawns nothing."); return; }
        foreach (var e in entries)
            if (e.prefab != null && e.weight > 0f)
                Debug.Log($"{name}: {e.prefab.name} = {e.weight / total * 100f:F1}%");
    }








}

