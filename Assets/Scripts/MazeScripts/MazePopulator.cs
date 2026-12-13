using System.Collections.Generic;
using UnityEngine;

// Fills the maze with stuff like upgrade pickups, corridor mobs, mini-bosses, room guards, coins, shopkeeper, etc
// Add ONE of these to the scene (like AudioManager), assign the MazeBuilder, and rules for spawns come from Room Profiles.
// Clears and refills whenever the maze regenerates.
public class MazePopulator : MonoBehaviour
{
    [SerializeField] MazeBuilder maze;

    [Header("Upgrades")]
    [Tooltip("Used for Upgrade points whose room profile has no pickup prefab.")]
    [SerializeField] GameObject defaultUpgradePrefab;

    [Header("Optional")]
    [SerializeField] GameObject coinPrefab;
    [SerializeField] GameObject shopkeeperPrefab;

    [Header("Mob target")]
    [SerializeField] Transform playerTarget;

    [Header("User when the Normal (corridor) profile has no mob tables")]
    [SerializeField] MobTable fallbackEnemies;
    [SerializeField] MobTable fallbackMiniBosses;

    readonly List<GameObject> spawned = new List<GameObject>();

    void OnEnable()
    {
        if (maze == null) return;
        maze.MazeBuilt += Populate;
        if (maze.IsBuilt) Populate(maze);
    }

    void OnDisable()
    {
        if (maze != null) maze.MazeBuilt -= Populate;
    }

    void Populate(MazeBuilder m)
    {
        foreach (var g in spawned) if (g != null) Destroy(g);
        spawned.Clear();

        var rng = new System.Random(m.CurrentSeed ^ 0x40B5); // same seed -> same mobs
        RoomProfile corridor = m.GetProfile(RoomType.Normal);

        foreach (var p in m.GetSpawnPoints(SpawnType.Upgrade))
        {
            RoomProfile profile = m.GetProfile(p.room);
            GameObject prefab = profile != null && profile.upgradePrefab != null
                ? profile.upgradePrefab
                : defaultUpgradePrefab;
            SpawnUpgrade(prefab, p, profile != null ? profile.upgradeLootTable : null);
        }

        MobTable enemies = corridor != null && corridor.mobs != null ? corridor.mobs : fallbackEnemies;
        foreach (var p in m.GetSpawnPoints(SpawnType.Enemy))
            SpawnMob(enemies != null ? enemies.Roll(rng) : null, p);

        MobTable minis = corridor != null && corridor.miniBosses != null ? corridor.miniBosses : fallbackMiniBosses;
        foreach (var p in m.GetSpawnPoints(SpawnType.MiniBoss))
            SpawnMob(minis != null ? minis.Roll(rng) : null, p);

        foreach (var p in m.GetSpawnPoints(SpawnType.RoomMob))
        {
            RoomProfile profile = m.GetProfile(p.room);
            SpawnMob(profile != null && profile.mobs != null ? profile.mobs.Roll(rng) : null, p);
        }

        foreach (var p in m.GetSpawnPoints(SpawnType.Coin)) Spawn(coinPrefab, p);
        foreach (var p in m.GetSpawnPoints(SpawnType.Shop)) Spawn(shopkeeperPrefab, p);

        Debug.Log($"Populator: spawned {spawned.Count} objects.");
    }

    void Spawn(GameObject prefab, MazeSpawnPoint point)
    {
        if (prefab == null) return;
        spawned.Add(Instantiate(prefab, point.transform.position, point.transform.rotation));
    }

    void SpawnUpgrade(GameObject prefab, MazeSpawnPoint point, UpgradeLootTable lootTable)
    {
        if (prefab == null)
        {
            if (lootTable != null)
                Debug.LogError($"Room profile '{point.room}' has an upgrade loot table but no pickup prefab is available.", this);
            return;
        }

        GameObject pickupObject = Instantiate(prefab, point.transform.position, point.transform.rotation);
        spawned.Add(pickupObject);

        if (lootTable == null) return;

        UpgradePickup pickup = pickupObject.GetComponentInChildren<UpgradePickup>(true);
        if (pickup == null)
        {
            Debug.LogError($"Upgrade prefab '{prefab.name}' has no UpgradePickup to receive the room profile's loot table.", pickupObject);
            return;
        }

        pickup.ApplyLootTableOverride(lootTable);
    }

    void SpawnMob(GameObject prefab, MazeSpawnPoint point)
    {
        if (prefab == null) return;

        GameObject mob = Instantiate(prefab, point.transform.position, point.transform.rotation);
        spawned.Add(mob);

        if (playerTarget == null)
        {
            PlayerHealth player = FindAnyObjectByType<PlayerHealth>();
            if (player != null) playerTarget = player.transform;
        }

        MobTargeting.AssignPlayerTarget(mob, playerTarget);
    }
}
