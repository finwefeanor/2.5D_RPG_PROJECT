// What kind of damage a hit deals. Set on the AbilityDefinition (data, rule 4).
// The target decides what it means: an Enemy picks its hurt sound by type (a burning
// skeleton has nothing to crack), later also hit VFX and resistances.
public enum DamageType
{
    Physical,
    Fire,
    Ice,
    Poison
}
