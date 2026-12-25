using UnityEngine;

/// <summary>Taş, demir, altın, elmas: kazma.</summary>
public class PlayerPixaxeState : PlayerGatherState
{
    // Pickaxing animasyonunda kazma iki kez iner
    public PlayerPixaxeState(StateMachine stateMachine, string animBoolName, CharacterController controller, Player player)
        : base(stateMachine, animBoolName, controller, player, GatherAction.Pickaxe, "Pickaxing", new[] { 0.055f, 0.555f }, 0.5f)
    {
    }
}
