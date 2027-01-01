// ============================================================
//  NavMeshAtStart.cs  -  Assets/Scripts/
//  Next to a NavMeshSurface that nobody has baked: makes the NavMesh
//  when the level starts. On the Cemetery and the Inn prefab, so they
//  work in any scene without a bake. Small flat levels only, it costs
//  a moment of loading.
//  Baked with the Bake button = this does nothing.
//  SandGround uses Make() too.
// ============================================================
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-300)]
[RequireComponent(typeof(NavMeshSurface))]
public class NavMeshAtStart : MonoBehaviour
{
    // Not in Awake: the colliders it is made from have to be there first.
    void Start() => Make(GetComponent<NavMeshSurface>());

    // False = there is a baked one already (or no surface at all).
    public static bool Make(NavMeshSurface surface)
    {
        if (surface == null || surface.navMeshData != null) return false;
        surface.BuildNavMesh();

        // Agents that woke up without a NavMesh stay dead until they are switched on again.
        foreach (NavMeshAgent agent in FindObjectsByType<NavMeshAgent>())
        {
            if (!agent.enabled || agent.isOnNavMesh) continue;
            agent.enabled = false;
            agent.enabled = true;
        }
        return true;
    }
}
