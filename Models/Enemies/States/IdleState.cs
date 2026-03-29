using Godot;

public partial class IdleState : EnemyState
{
	[Export] public float LookInterval = 3.0f;

	private float _lookTimer;

	public override void Enter()
	{
		_lookTimer = LookInterval;
	}

	public override void Update(float delta)
	{
		if (Enemy.IsPlayerInDetectionRange())
		{
			StateMachine.TransitionTo("ChaseState");
			return;
		}

		_lookTimer -= delta;
		if (_lookTimer <= 0)
		{
			_lookTimer = LookInterval;
			Enemy.RotateY((float)GD.RandRange(-Mathf.Pi / 2, Mathf.Pi / 2));
		}
	}

	public override void PhysicsUpdate(float delta)
	{
		Enemy.ApplyGravityAndSlide(delta);
	}
}
