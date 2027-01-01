using System.Diagnostics.CodeAnalysis;
using UnityEngine;

public interface ICombatTarget
{
    Transform Root { get; } // what to chase / face
    float Radius { get; }   // for edge distance

    bool IsAlive { get; }

    // True = the hit landed. False = avoided (dash invulnerability, already dead): no hit sound.
    bool TakeDamage(int damage);

    // armourDamage = armour points one point of damage costs (crossbow 2). Without armour: a normal hit.
    bool TakeDamage(int damage, float armourDamage) => TakeDamage(damage);

}
