using Godot;

public partial class ChaseState : EnemyState
{
	[Export] public float PathUpdateInterval = 0.25f;

	private float _pathTimer;

	public override void Enter()
	{
		_pathTimer = 0;
	}

	public override void Update(float delta)
	{
		if (!Enemy.IsPlayerInDetectionRange())
		{
			StateMachine.TransitionTo(Enemy.ShouldPatrol ? "PatrolState" : "IdleState");
			return;
		}

		if (Enemy.IsPlayerInAttackRange())
		{
			StateMachine.TransitionTo("AttackState");
			return;
		}

		_pathTimer += delta;
		if (_pathTimer >= PathUpdateInterval)
		{
			_pathTimer = 0;
			Enemy.NavigationAgent.TargetPosition = Enemy.Player.GlobalPosition;
		}
	}

	public override void PhysicsUpdate(float delta)
	{
		Enemy.NavigateAndSlide(Enemy.ChaseSpeed, delta);
	}
}
