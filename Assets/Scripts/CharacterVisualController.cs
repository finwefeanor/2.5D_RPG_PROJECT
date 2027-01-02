// ============================================================
//  CharacterVisualController.cs  -  Assets/Scripts/
//  Attach to the Player GameObject.
//
//  Listens to EquipmentManager.OnEquipmentChanged and
//  updates the 3D outfit child object accordingly.
//  This is the ONLY script that touches the visual -
//  no other script should enable/disable the outfit directly.
// ============================================================
using UnityEngine;
using UnityEngine.Serialization;

public class CharacterVisualController : MonoBehaviour
{
    [Header("Equipment pieces (filled at runtime by PlayerClass from the CharacterVisual)")]
    [FormerlySerializedAs("hatObject")]
    public GameObject headPiece;
    [FormerlySerializedAs("outfitObject")]
    public GameObject chestPiece;

    [Header("Hand sockets (drag handslot.l / handslot.r Transforms here)")]
    public Transform rightHandSocket;
    public Transform leftHandSocket;

    private BodyParts _bodyParts;   // on the model: chest items that replace parts of the body

    private EquipmentManager _equipmentManager;
    private Material _chestMaterial;

    private GameObject _currentRightHandInstance;
    private GameObject _currentLeftHandInstance;

    // Weapon aiming (ItemData.aimWhileAttacking)
    private const float AimBlendTime = 0.08f;
    private ItemData _rightHandItem;
    private PlayerAttack _playerAttack;
    private float _aimWeight;   // 0 = held in the hand, 1 = pointing at the target

    private BowString _bowString;   // null = no bow in the hand
    private Animator _animator;

    // Weapon shown only while an ability plays (AbilityDefinition.swapWeapon), e.g. a dagger
    private GameObject _swapInstance;

    // Called by PlayerClass: once at startup (before this Awake) and again on every
    // runtime class switch. Takes over the new model's pieces and sockets.
    public void BindVisual(CharacterVisual v)
    {
        headPiece       = v.headPiece;
        chestPiece      = v.chestPiece;
        rightHandSocket = v.rightHandSocket;
        leftHandSocket  = v.leftHandSocket;

        _animator = v.animator;
        _bodyParts = v.GetComponent<BodyParts>();
        if (_bodyParts == null) _bodyParts = v.gameObject.AddComponent<BodyParts>();

        // Own material copy for the chest piece, so tinting it doesn't recolour the
        // whole shared KayKit 'skeleton' material (every skeleton in the scene uses it).
        _chestMaterial = null;
        if (chestPiece != null)
        {
            var renderer = chestPiece.GetComponent<Renderer>();
            if (renderer != null)
                _chestMaterial = renderer.material = new Material(renderer.sharedMaterial);
        }

        // Pieces are part of the model and visible by default - hide until equipped.
        if (headPiece  != null) headPiece.SetActive(false);
        if (chestPiece != null) chestPiece.SetActive(false);
    }

    // Re-applies everything equipped to the current model (after a class switch).
    public void Refresh() => RefreshVisuals();

    void Awake()
    {
        _playerAttack = GetComponent<PlayerAttack>();
        _equipmentManager = GetComponent<EquipmentManager>();
        if (_equipmentManager == null)
        {
            Debug.LogError("CharacterVisualController requires EquipmentManager on the same GameObject.");
            return;
        }

        // Piece setup (material copy, hiding) happens in BindVisual.

        // Subscribe to equipment changes
        _equipmentManager.OnEquipmentChanged += RefreshVisuals;
    }

    void OnDestroy()
    {
        // Always unsubscribe to avoid memory leaks
        if (_equipmentManager != null)
            _equipmentManager.OnEquipmentChanged -= RefreshVisuals;
    }

    void RefreshVisuals()
    {
        // No early return on a missing outfit: models without one (Barbarian, Rogue)
        // must still show weapons. Every block below null-checks its own object.
        // Check if any visual slot is filled (Head or Chest)
        var headItem = _equipmentManager.GetEquipped(EquipSlot.Head);
        var chestItem = _equipmentManager.GetEquipped(EquipSlot.Chest);
        var rightHandItem = _equipmentManager.GetEquipped(EquipSlot.RightHand); //added
        var leftHandItem = _equipmentManager.GetEquipped(EquipSlot.LeftHand); //added

        // Real armour takes the place of body parts. The cloak would stick through it.
        BodyPartSet armour = chestItem != null ? chestItem.bodyParts : null;
        if (_bodyParts != null) _bodyParts.Wear(armour);

        // Chest piece: shown while a Chest item is equipped, tinted by its outfitColor.
        if (chestPiece != null)
        {
            chestPiece.SetActive(chestItem != null && armour == null);
            if (chestItem != null && _chestMaterial != null)
                _chestMaterial.color = chestItem.outfitColor;
        }

        // Head piece: shown while a Head item is equipped.
        if (headPiece != null)
            headPiece.SetActive(headItem != null);

        // Weapons/shield: spawn prefab at socket
        _rightHandItem = rightHandItem;
        bool bow = rightHandItem != null && rightHandItem.heldInLeftHand;
        ShowInHand(rightHandItem != null && !bow ? rightHandItem.equipPrefab : null, rightHandSocket,
                   rightHandItem != null ? rightHandItem.equipPositionOffset : Vector3.zero,
                   rightHandItem != null ? rightHandItem.equipRotationOffset : Vector3.zero,
                   ref _currentRightHandInstance);

        // Left hand: a bow, the second weapon of a pair, else the LeftHand item (shield).
        if (bow)
            ShowInHand(rightHandItem.equipPrefab, leftHandSocket, rightHandItem.equipPositionOffset,
                       rightHandItem.equipRotationOffset, ref _currentLeftHandInstance);
        else if (rightHandItem != null && rightHandItem.offHandPrefab != null)
            ShowInHand(rightHandItem.offHandPrefab, leftHandSocket, Vector3.zero,
                       rightHandItem.offHandRotationOffset, ref _currentLeftHandInstance);
        else
            ShowInHand(leftHandItem != null ? leftHandItem.equipPrefab : null, leftHandSocket,
                       leftHandItem != null ? leftHandItem.equipPositionOffset : Vector3.zero,
                       leftHandItem != null ? leftHandItem.equipRotationOffset : Vector3.zero,
                       ref _currentLeftHandInstance);

        _bowString = bow && _currentLeftHandInstance != null ? _currentLeftHandInstance.GetComponent<BowString>() : null;
        if (_bowString != null) _bowString.Bind(transform, _animator, rightHandSocket);
    }

    // After the Animator posed the hand: a crossbow points where the player faces while shooting
    // (the clips turn the hand sideways). Set from scratch every frame, so nothing adds up.
    void LateUpdate()
    {
        UpdateSwapWeapon();
        UpdateBow();

        if (_currentRightHandInstance == null || _rightHandItem == null || !_rightHandItem.aimWhileAttacking)
        {
            _aimWeight = 0f;
            return;
        }

        bool attacking = _playerAttack != null && _playerAttack.IsAttacking;
        _aimWeight = Mathf.MoveTowards(_aimWeight, attacking ? 1f : 0f, Time.deltaTime / AimBlendTime);

        Transform weapon = _currentRightHandInstance.transform;
        Quaternion held = weapon.parent.rotation * Quaternion.Euler(_rightHandItem.equipRotationOffset);
        weapon.rotation = _aimWeight > 0f
            ? Quaternion.Slerp(held, Quaternion.LookRotation(transform.forward, Vector3.up), _aimWeight)
            : held;
    }

    // An arrow is on the string from the start of the attack until it leaves. BowString does the rest.
    void UpdateBow()
    {
        if (_bowString == null) return;
        bool draws = _playerAttack != null && _playerAttack.IsBeforeHit &&
                     _playerAttack.CurrentSwing == _rightHandItem.attack;
        if (draws) _bowString.Nock(0.15f);   // the attack has blended in by then
        else _bowString.Release();
    }

    // The Rogue's hidden dagger: replaces the crossbow in the hand during the ability. An
    // equipped melee weapon is kept - it can do the stabbing itself.
    void UpdateSwapWeapon()
    {
        AbilityDefinition swing = _playerAttack != null ? _playerAttack.CurrentSwing : null;
        bool holdsMelee = _rightHandItem != null && _rightHandItem.attack != null &&
                          _rightHandItem.attack.delivery == AbilityDelivery.Melee;
        bool swap = swing != null && swing.swapWeapon != null && !holdsMelee && rightHandSocket != null;

        if (swap && _swapInstance == null)
        {
            _swapInstance = Instantiate(swing.swapWeapon, rightHandSocket);
            _swapInstance.transform.localPosition = Vector3.zero;
            _swapInstance.transform.localRotation = Quaternion.Euler(swing.swapWeaponRotation);
            _swapInstance.transform.localScale = Vector3.one * swing.swapWeaponScale;
        }
        else if (!swap && _swapInstance != null)
        {
            Destroy(_swapInstance);
            _swapInstance = null;
        }

        if (_currentRightHandInstance != null && _currentRightHandInstance.activeSelf == swap)
            _currentRightHandInstance.SetActive(!swap);
        if (_bowString != null && _bowString.gameObject.activeSelf == swap) _bowString.gameObject.SetActive(!swap);
    }

    // Replaces what one hand holds. prefab null = empty hand.
    void ShowInHand(GameObject prefab, Transform socket, Vector3 position, Vector3 rotation,
                    ref GameObject currentInstance)
    {
        if (currentInstance != null)
        {
            Destroy(currentInstance);
            currentInstance = null;
        }

        if (prefab != null && socket != null)
        {
            currentInstance = Instantiate(prefab, socket);
            currentInstance.transform.localPosition = position;
            currentInstance.transform.localRotation = Quaternion.Euler(rotation);
            currentInstance.transform.localScale = Vector3.one;
        }
    }




}