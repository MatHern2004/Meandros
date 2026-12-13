using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Meandros/Room Profile", fileName = "NewRoomProfile")]
public class RoomProfile : ScriptableObject
{
    public RoomType roomType = RoomType.Treasure;

    [Header("Look (special rooms only)")]
    [Tooltip("Props placed in every room of this type. If empty, the MazeBuilder's old Room Dressings list is used for this type.")]
    public List<DressingProp> props = new List<DressingProp>();

    [Header("Upgrades")]
    [Tooltip("Pickup prefab spawned on Upgrade points in this room type. Empty = the populator's default pickup.")]
    public GameObject upgradePrefab;
    [Tooltip("Overrides the pickup prefab's loot table for this room type. If this table has no upgrades, the prefab's table is used.")]
    public UpgradeLootTable upgradeLootTable;

    [Header("Mobs")]
    [Tooltip("Mobs that can spawn here. Leave empty so nothing spawns. Normal = corridor enemies, Hallway = chasers, others = guards.")]
    public MobTable mobs;
    [Tooltip("Only used by the Normal profile: mini-boss table for MiniBoss points in corridors.")]
    public MobTable miniBosses;
    [Tooltip("Special rooms only: mobs placed inside each room of this type (0-4, in the corners). Needs a mob table above.")]
    [Range(0, 4)] public int guardsPerRoom = 0;
}