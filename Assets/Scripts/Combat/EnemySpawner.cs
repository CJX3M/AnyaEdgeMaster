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
