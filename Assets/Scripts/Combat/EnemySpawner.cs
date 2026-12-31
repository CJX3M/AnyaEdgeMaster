using System.Collections.Generic;
using UnityEngine;

// Test tool: respawns the enemy group on demand (or automatically once everyone is dead), with a level that scales them.
public class EnemySpawner : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        public GameObject prefab;
        public float offset; // spawn distance from the player, along x
    }

    public Entry[] entries;
    public Transform target;
    public int enemyLevel = 1;
    public bool autoRespawn;

    float emptyTimer;

    void Start() => Respawn();

    public void Respawn()
    {
        foreach (var e in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)) Destroy(e.gameObject);
        foreach (var entry in entries) Spawn(entry);
    }

    // Replaces the group: how many of each prefab (by name). Two of every three come from the right.
    public void SetGroup(Dictionary<string, int> counts, int level)
    {
        var group = new List<Entry>();
        float right = 6f, left = -9f;
        foreach (var kv in counts)
        {
            var known = System.Array.Find(entries, e => e.prefab != null && e.prefab.name == kv.Key);
            if (known == null) { if (kv.Value > 0) Debug.LogWarning("EnemySpawner: there is no enemy called " + kv.Key); continue; }
            for (int i = 0; i < kv.Value; i++)
            {
                bool fromLeft = group.Count % 3 == 2;
                group.Add(new Entry { prefab = known.prefab, offset = fromLeft ? left : right });
                if (fromLeft) left -= 3f; else right += 3f;
            }
        }
        entries = group.ToArray();
        enemyLevel = Mathf.Clamp(level, 1, 30);
    }

    public void ChangeLevel(int delta) => enemyLevel = Mathf.Clamp(enemyLevel + delta, 1, 30);

    void Update()
    {
        if (!autoRespawn) return;
        bool anyAlive = false;
        foreach (var e in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
            if (!e.GetComponent<Health>().Dead) { anyAlive = true; break; }
        emptyTimer = anyAlive ? 0f : emptyTimer + Time.unscaledDeltaTime;
        if (emptyTimer > 1.5f) { emptyTimer = 0f; Respawn(); }
    }

    void Spawn(Entry entry)
    {
        var go = Instantiate(entry.prefab, new Vector3(target.position.x + entry.offset, 0.05f, 0f), Quaternion.identity);
        var ai = go.GetComponent<EnemyAI>();
        var health = go.GetComponent<Health>();
        ai.target = target;

        int extra = Mathf.Max(0, enemyLevel - 1);
        if (extra == 0) return;
        health.SetMax(Mathf.RoundToInt(health.maxHp * (1f + 0.3f * extra)), true);
        ai.armorClass += extra / 2;
        ai.attackBonus += extra / 2;
        ai.damageBonus += extra / 2;
        ai.damageDice += extra / 5;
        ai.xpReward = Mathf.RoundToInt(ai.xpReward * (1f + 0.35f * extra));
        ai.goldReward = Mathf.RoundToInt(ai.goldReward * (1f + 0.35f * extra));
        ai.enemyName += " Lv" + enemyLevel;
    }
}
