// ============================================================
//  BodyPartSet.cs  -  Assets/Scripts/
//  Data: parts of one KayKit character that another one wears
//  (a skull in the Knight's helmet, plate armour on the Barbarian).
//  Works between all characters with the same skeleton (Rig_Medium).
//  Create: Assets -> Create -> RPG -> Body Part Set.
//  Used by BodyParts (an enemy's fixed look) and ItemData.bodyParts
//  (a chest item that changes the body).
// ============================================================
using UnityEngine;

[CreateAssetMenu(fileName = "NewBodyPartSet", menuName = "RPG/Body Part Set")]
public class BodyPartSet : ScriptableObject
{
    [Tooltip("The character the parts come from: drag its FBX here.")]
    public GameObject from;

    [Tooltip("Parts to take, by the end of their name: Head, Jaw, Eyes, Helmet, HelmetVisor, Body, ArmLeft, " +
             "ArmRight, LegLeft, LegRight, Cape, Cloak, Hat, Hood.")]
    public string[] parts;

    [Tooltip("The wearer's own parts that disappear meanwhile. Same names.")]
    public string[] hides;

    [Tooltip("Material for the taken parts. Empty = the one from the FBX.")]
    public Material material;

    // "Knight_ArmLeft" is the part "ArmLeft".
    public static bool Lists(string[] names, string objectName)
    {
        if (names == null) return false;
        foreach (string part in names)
            if (!string.IsNullOrEmpty(part) && objectName.EndsWith("_" + part, System.StringComparison.Ordinal)) return true;
        return false;
    }
}
