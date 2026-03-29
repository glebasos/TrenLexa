using Godot;

public partial class AttackState : EnemyState
{
	private float _cooldownTimer;

	public override void Enter()
	{
		_cooldownTimer = 0;
	}

	public override void Update(float delta)
	{
		if (!Enemy.IsPlayerInDetectionRange())
		{
			StateMachine.TransitionTo(Enemy.ShouldPatrol ? "PatrolState" : "IdleState");
			return;
		}

		if (!Enemy.IsPlayerInAttackRange())
		{
			StateMachine.TransitionTo("ChaseState");
			return;
		}

		_cooldownTimer -= delta;
		if (_cooldownTimer <= 0)
		{
			_cooldownTimer = Enemy.AttackCooldown;
			Enemy.PerformAttack();
		}
	}

	public override void PhysicsUpdate(float delta)
	{
		// Face the player
		if (Enemy.Player != null)
		{
			var lookTarget = Enemy.Player.GlobalPosition with { Y = Enemy.GlobalPosition.Y };
			Enemy.LookAt(lookTarget);
		}

		Enemy.ApplyGravityAndSlide(delta);
	}
}
