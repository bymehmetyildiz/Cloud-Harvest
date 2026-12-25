using UnityEngine;

/// <summary>Elle alma: yerdeki eşyayı kaldırır ya da mantar gibi kaynağı koparıp eline alır.</summary>
public class PlayerInteractState : PlayerState
{
    const float GrabTime = 0.4f; // elin en ileri uzandığı an
    const float EndTime = 0.7f;

    Collectible plant;
    CarryItem item;
    bool grabbed;
    float age;

    public PlayerInteractState(StateMachine stateMachine, string animBoolName, CharacterController controller, Player player) : base(stateMachine, animBoolName, controller, player)
    {
    }

    public override void Enter()
    {
        base.Enter();
        item = player.gathering.TargetItem;
        plant = item ? null : player.gathering.Target;
        grabbed = false;
        age = 0;
    }

    public override void Update()
    {
        base.Update();
        age += Time.deltaTime;
        if (!grabbed)
        {
            if (player.IsMoving()) { stateMachine.ChangeState(player.moveState); return; }
            if (!item && !(plant && plant.CanHarvest)) { stateMachine.ChangeState(player.idleState); return; }
            player.Face(item ? item.transform.position : plant.Body.center);
            if (age < GrabTime) return;
            grabbed = true;
            player.gathering.Lift(item ? item : player.gathering.Break(plant));
        }
        else if (age >= EndTime || player.IsMoving())
            stateMachine.ChangeState(player.idleState);
    }
}
