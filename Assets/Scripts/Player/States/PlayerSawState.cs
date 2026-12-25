using UnityEngine;

/// <summary>Ağaç ve odun: testere.</summary>
public class PlayerSawState : PlayerGatherState
{
    public PlayerSawState(StateMachine stateMachine, string animBoolName, CharacterController controller, Player player)
        : base(stateMachine, animBoolName, controller, player, GatherAction.Saw, "Sawing", new[] { 0.5f }, 0.38f)
    {
    }
}
