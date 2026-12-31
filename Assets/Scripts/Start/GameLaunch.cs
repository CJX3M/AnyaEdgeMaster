using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// Goes from the title to a level and back, and sets the level up from a StartConfig.
// Pressing Play directly on the Arena scene still works: nothing here touches it.
public static class GameLaunch
{
    public const string TitleScene = "Title";
    static StartConfig current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reset() => current = null;

    public static void NewGame() => Begin(new StartConfig());

    public static void Begin(StartConfig config)
    {
        current = config;
        GameState.ClearFlags();
        Load();
    }

    // Same level, same start (after a defeat).
    public static void Restart() => Load();

    public static void ToTitle() => LoadingScreen.Load(TitleScene, "", CleanUp);

    static void Load()
    {
        if (current == null) { LoadingScreen.Load(SceneManager.GetActiveScene().name, "", CleanUp); return; }
        var stage = Stage.Get(current.stage);
        LoadingScreen.Load(stage.scene, stage.label, () => { CleanUp(); Apply(current, stage); });
    }

    static void CleanUp() { CombatLog.Lines.Clear(); DamagePopups.Active.Clear(); }

    // Runs after every Awake of the new scene and before any Start, so the spawner already creates the chosen enemies.
    static void Apply(StartConfig c, Stage stage)
    {
        StageBackdrop.Show(stage);
        if (!stage.npcs) foreach (var npc in Object.FindObjectsByType<Npc>(FindObjectsSortMode.None)) npc.gameObject.SetActive(false);
        if (!c.custom) return;

        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player == null) { Debug.LogError("GameLaunch: there is no player in " + stage.scene); return; }

        var stats = player.GetComponent<CharacterStats>();
        stats.StartAt(c.level);
        stats.EquipWeapon(c.weapon);
        stats.EquipArmor(c.armor);

        var loadout = player.GetComponent<ComboLoadout>();
        for (int i = 0; i < ComboLoadout.MaxSlots; i++) loadout.combo[i] = loadout.knownMoves.FirstOrDefault(m => m != null && m.name == c.combo[i]);

        var kits = player.GetComponent<SpecialKits>();
        foreach (var k in kits.kits)
        {
            if (!c.HasSpell(k.neutral)) k.neutral = null;
            if (!c.HasSpell(k.up)) k.up = null;
            if (!c.HasSpell(k.down)) k.down = null;
            if (!c.HasSpell(k.forward)) k.forward = null;
        }
        kits.Select(c.element);

        player.GetComponent<Inventory>().StartWith(c.items.ToDictionary(i => i.id, i => i.n), c.gold);

        var spawner = Object.FindFirstObjectByType<EnemySpawner>();
        if (spawner != null) spawner.SetGroup(c.enemies.ToDictionary(e => e.id, e => e.n), c.enemyLevel);
    }
}
