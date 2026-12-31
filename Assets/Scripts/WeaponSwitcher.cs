// ============================================================
//  WeaponSwitcher.cs  -  Assets/Scripts/
//  On the Player. Changes the weapon while fighting, without the
//  inventory:
//    1..6 = that weapon, X = back to the last one (crossbow <-> daggers)
//    WeaponBarUI = the same by click / tap
//  Its list = the owned weapons this class and level may use, in the
//  order of the inventory (drag one onto another there to change it).
//
//  WHEN: not before the running swing or shot has landed; the wish is
//  remembered until then. WHAT is worn stays EquipmentManager's job.
// ============================================================
using System.Collections.Generic;
using UnityEngine;

public class WeaponSwitcher : MonoBehaviour
{
    private const int MaxWeapons = 6;

    [Tooltip("Back to the weapon held before.")]
    [SerializeField] private KeyCode lastWeaponKey = KeyCode.X;

    [SerializeField] private AudioClip sound;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.4f;

    private readonly List<ItemData> weapons = new List<ItemData>();
    private InventoryManager inventory;
    private EquipmentManager equipment;
    private PlayerAttack attack;
    private PlayerHealth health;
    private ItemData held;
    private ItemData last;     // held before this one
    private ItemData wanted;   // chosen, waits for the swing

    public IReadOnlyList<ItemData> Weapons => weapons;

    // The key of this weapon, 1..6. 0 = it has none.
    public int NumberOf(ItemData item) => weapons.IndexOf(item) + 1;

    // What the bar marks: already the new one while the swing still ends.
    public ItemData Chosen => wanted != null ? wanted : held;

    void Awake()
    {
        inventory = GetComponent<InventoryManager>();
        equipment = GetComponent<EquipmentManager>();
        attack = GetComponent<PlayerAttack>();
        health = GetComponent<PlayerHealth>();
    }

    void OnEnable()
    {
        equipment.OnEquipmentChanged += Refresh;
        GameEvents.OnInventoryChanged += Refresh;
        GameEvents.OnPlayerClassChanged += HandleClassChanged;   // also a level-up
        GameEvents.OnWeaponPressed += Choose;
    }

    void OnDisable()
    {
        equipment.OnEquipmentChanged -= Refresh;
        GameEvents.OnInventoryChanged -= Refresh;
        GameEvents.OnPlayerClassChanged -= HandleClassChanged;
        GameEvents.OnWeaponPressed -= Choose;
    }

    void Start() => Refresh();

    private void HandleClassChanged(CharacterClassDefinition _) => Refresh();

    void Update()
    {
        if (Time.timeScale == 0f) return;   // a menu is open

        for (int i = 0; i < weapons.Count; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Choose(i);
        if (lastWeaponKey != KeyCode.None && Input.GetKeyDown(lastWeaponKey)) ChooseLast();

        if (wanted != null && attack.CanSwitchWeapon) Switch();
    }

    private void Choose(int index)
    {
        if (index < 0 || index >= weapons.Count || !health.IsAlive) return;
        wanted = weapons[index] != held ? weapons[index] : null;   // the held one again = changed my mind
        GameEvents.WeaponsChanged(this);
    }

    private void ChooseLast()
    {
        int index = last != null ? weapons.IndexOf(last) : -1;
        // Nothing held before: just the next one.
        if (index < 0 && weapons.Count > 0) index = (weapons.IndexOf(held) + 1) % weapons.Count;
        Choose(index);
    }

    private void Switch()
    {
        ItemData next = wanted;
        wanted = null;
        UiSound.Play(sound, volume);
        inventory.EquipOwnedItem(next);   // comes back through Refresh
    }

    // Something was bought, worn, taken off, or became usable.
    private void Refresh()
    {
        weapons.Clear();
        foreach (ItemData item in inventory.OwnedItems)
            if (item.slot == EquipSlot.RightHand && equipment.CanUse(item) && weapons.Count < MaxWeapons) weapons.Add(item);

        ItemData now = equipment.GetEquipped(EquipSlot.RightHand);
        if (now != held)
        {
            if (held != null) last = held;
            held = now;
        }
        if (wanted != null && (wanted == held || !weapons.Contains(wanted))) wanted = null;
        GameEvents.WeaponsChanged(this);
    }
}
