using System.Diagnostics.CodeAnalysis;
using UnityEngine;

public interface ICombatTarget
{
    Transform Root { get; } // what to chase / face
    float Radius { get; }   // for edge distance

    bool IsAlive { get; }

    // True = the hit landed. False = avoided (dash invulnerability, already dead): no hit sound.
    bool TakeDamage(int damage);

}
