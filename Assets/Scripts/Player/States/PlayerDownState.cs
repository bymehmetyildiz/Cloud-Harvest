/// <summary>Dövüşte yenildi: yere yığılır, "Tekrar dene" diyene kadar kıpırdamaz.</summary>
public class PlayerDownState : PlayerState
{
    public PlayerDownState(StateMachine stateMachine, string animBoolName, UnityEngine.CharacterController controller, Player player) : base(stateMachine, animBoolName, controller, player)
    {
    }
}
