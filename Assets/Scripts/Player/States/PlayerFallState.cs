using UnityEngine;

/// <summary>Uçurumdan düşüş: çarpışma kapalı, FallGuard "Oyun bitti" ekranını açar.</summary>
public class PlayerFallState : PlayerState
{
    float speed;

    public PlayerFallState(StateMachine stateMachine, string animBoolName, CharacterController controller, Player player) : base(stateMachine, animBoolName, controller, player)
    {
    }

    public override void Enter()
    {
        base.Enter();
        controller.enabled = false;
        speed = 3;
    }

    public override void Exit()
    {
        base.Exit();
        controller.enabled = true;
    }

    public override void Update()
    {
        base.Update();
        if (player.transform.position.y < -40) return;
        speed += 12 * Time.deltaTime;
        player.transform.position += Vector3.down * speed * Time.deltaTime;
        player.transform.Rotate(0, 200 * Time.deltaTime, 0);
    }
}
