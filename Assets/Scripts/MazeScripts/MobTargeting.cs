using Pathfinding;
using UnityEngine;

public static class MobTargeting
{
    public static void AssignPlayerTarget(GameObject mob, Transform target)
    {
        AIDestinationSetter destinationSetter = mob.GetComponentInChildren<AIDestinationSetter>(true);
        if (destinationSetter == null)
        {
            Debug.LogError($"Mob '{mob.name}' has no AIDestinationSetter.", mob);
            return;
        }

        if (destinationSetter.GetComponent<IAstarAI>() == null)
        {
            Debug.LogError($"Mob '{mob.name}' needs an A* movement component on the AIDestinationSetter object.", mob);
            return;
        }

        if (target == null)
        {
            Debug.LogError($"Cannot set a destination for mob '{mob.name}': no player target was assigned or found.", mob);
            return;
        }

        destinationSetter.target = target;
    }
}
