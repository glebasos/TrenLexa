using Godot;

public partial class DeadState : EnemyState
{
	[Export] public float DespawnDelay = 3.0f;

	public override void Enter()
	{
		Enemy.SetCollisionLayerValue(1, false);
		Enemy.SetCollisionMaskValue(1, false);
		Enemy.Velocity = Vector3.Zero;

		var timer = GetTree().CreateTimer(DespawnDelay);
		timer.Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(Enemy))
				Enemy.QueueFree();
		};
	}

	public override void PhysicsUpdate(float delta)
	{
		Enemy.ApplyGravityAndSlide(delta);
	}
}
