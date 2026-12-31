/// <summary>Trende ayakta yolculuk: yürüme ve yerçekimi kapalı, konumu tren belirler.</summary>
public class PlayerRideState : PlayerState
{
    public PlayerRideState(StateMachine stateMachine, string animBoolName, UnityEngine.CharacterController controller, Player player) : base(stateMachine, animBoolName, controller, player)
    {
    }

    public override void Enter()
    {
        base.Enter();
        controller.enabled = false;
    }

    public override void Exit()
    {
        base.Exit();
        controller.enabled = true;
    }
}
