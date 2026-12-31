// ============================================================
//  TreasureChest.cs  -  Assets/Scripts/
//  A chest with guards. Every enemy within guardRadius when the level
//  starts is a guard - nothing to wire, just put enemies next to it.
//  While one of them lives the chest stays shut. Then the player only
//  has to walk up to it: the lid opens and it gives
//    - the first item of the list that fits the class and level and
//      isn't owned yet
//    - gold (double if there is no item left)
//  The GoalMarker on the same object is its goal text.
// ============================================================
using System;
using System.Collections.Generic;
using UnityEngine;

public class TreasureChest : MonoBehaviour
{
    [Serializable]
    public class Reward
    {
        [Tooltip("Only for this class. Empty = every class.")]
        public CharacterClassDefinition onlyFor;
        public ItemData item;
    }

    [Header("Guards")]
    [Tooltip("Enemies this close at the start guard the chest (metres).")]
    [SerializeField] private float guardRadius = 8f;

    [Header("Inside")]
    [SerializeField] private Reward[] rewards;
    [SerializeField] private int gold = 60;

    [Header("Opening")]
    [Tooltip("The player opens it by coming this close (metres).")]
    [SerializeField] private float openDistance = 2.4f;
    [SerializeField] private Transform lid;
    [Tooltip("Degrees around the lid's X axis when it is open.")]
    [SerializeField] private float openAngle = -110f;
    [SerializeField] private float openTime = 0.7f;
    [Tooltip("Switched on when the guards are dead: the glow that says 'open me'.")]
    [SerializeField] private GameObject readyGlow;
    [SerializeField] private AudioClip openSound;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.7f;

    private readonly List<Enemy> guards = new List<Enemy>();
    private GoalMarker goal;
    private int shownLeft = -1;
    private bool opened;
    private float opening;      // 0..1

    void Start()
    {
        goal = GetComponent<GoalMarker>();
        if (readyGlow != null) readyGlow.SetActive(false);

        foreach (Enemy enemy in FindObjectsByType<Enemy>())
            if (Flat(enemy.transform.position - transform.position).magnitude <= guardRadius) guards.Add(enemy);
    }

    void Update()
    {
        if (opened)
        {
            MoveLid();
            return;
        }

        int left = GuardsLeft();
        if (left != shownLeft) ShowState(left);
        if (left > 0) return;

        PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player == null || player.Health == null || !player.Health.IsAlive) return;
        if (Flat(player.transform.position - transform.position).magnitude <= openDistance) Open(player);
    }

    private int GuardsLeft()
    {
        int left = 0;
        foreach (Enemy guard in guards)
            if (guard != null && !guard.IsDead) left++;
        return left;
    }

    private void ShowState(int left)
    {
        if (left == 0 && shownLeft > 0) GameEvents.Notice("The guards are gone. Open the chest!");
        shownLeft = left;
        if (readyGlow != null) readyGlow.SetActive(left == 0);
        if (goal != null) goal.Text = left > 0 ? $"Treasure! Defeat the guards ({left} left)" : "Open the chest";
    }

    private void Open(PlayerRefs player)
    {
        opened = true;
        UiSound.Play(openSound, volume);
        if (goal != null) goal.Complete();
        MapIcon icon = GetComponent<MapIcon>();
        if (icon != null) icon.enabled = false;   // nothing to find here any more

        ItemData item = PickItem(player);
        int coins = item != null ? gold : gold * 2;
        player.Inventory.AddGold(coins);
        if (item != null) player.Inventory.AddItem(item);
        GameEvents.Notice(item != null ? $"You found: {item.itemName.Replace('_', ' ')} and {coins} gold" : $"You found {coins} gold");
    }

    private ItemData PickItem(PlayerRefs player)
    {
        CharacterClassDefinition playerClass = player.Class != null ? player.Class.Definition : null;
        foreach (Reward reward in rewards)
        {
            if (reward.item == null || (reward.onlyFor != null && reward.onlyFor != playerClass)) continue;
            if (!player.Inventory.OwnsItem(reward.item) && player.Equipment.CanUse(reward.item)) return reward.item;
        }
        return null;
    }

    private void MoveLid()
    {
        if (lid == null || opening >= 1f) return;
        opening = Mathf.Min(1f, opening + Time.deltaTime / Mathf.Max(0.01f, openTime));
        float swing = 1f - (1f - opening) * (1f - opening);   // fast first, then settles
        lid.localRotation = Quaternion.Euler(openAngle * swing, 0f, 0f);
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, guardRadius);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, openDistance);
    }
}
