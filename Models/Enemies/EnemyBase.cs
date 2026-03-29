using Godot;
using Godot.Collections;

public partial class EnemyBase : CharacterBody3D
{
	public enum AttackMode { Melee, Ranged }

	[ExportGroup("Movement")]
	[Export] public float MoveSpeed = 3.5f;
	[Export] public float ChaseSpeed = 5.5f;
	[Export] public float Acceleration = 50.0f;

	[ExportGroup("Detection")]
	[Export] public float DetectionRange = 15.0f;
	[Export] public float AttackRange = 2.0f;

	[ExportGroup("Combat")]
	[Export] public AttackMode Mode = AttackMode.Melee;
	[Export] public float Damage = 10.0f;
	[Export] public float AttackCooldown = 1.5f;

	[ExportGroup("Patrol")]
	[Export] public bool ShouldPatrol = false;
	[Export] public Array<Node3D> PatrolPoints = new();

	public Player Player { get; private set; }
	public NavigationAgent3D NavigationAgent { get; private set; }
	public HealthComponent Health { get; private set; }
	public StateMachine StateMachine { get; private set; }

	private RayCast3D _attackRay;

	public override void _Ready()
	{
		NavigationAgent = GetNode<NavigationAgent3D>("NavigationAgent3D");
		Health = GetNode<HealthComponent>("HealthComponent");
		StateMachine = GetNode<StateMachine>("StateMachine");

		Health.Died += () => StateMachine.TransitionTo("DeadState");

		Player = GetTree().GetFirstNodeInGroup("Player") as Player;

		if (Mode == AttackMode.Ranged)
		{
			_attackRay = new RayCast3D { CollisionMask = 0xFFFFFFFF };
			AddChild(_attackRay);
		}
	}

	/// <summary>
	/// Moves along the current navigation path, applies gravity, and calls MoveAndSlide.
	/// Call this from state PhysicsUpdate.
	/// </summary>
	public void NavigateAndSlide(float speed, float delta)
	{
		if (!NavigationAgent.IsNavigationFinished())
		{
			Vector3 nextPos = NavigationAgent.GetNextPathPosition();
			Vector3 dir = (nextPos - GlobalPosition).Normalized();
			dir.Y = 0;

			Velocity = new Vector3(
				Mathf.MoveToward(Velocity.X, dir.X * speed, Acceleration * delta),
				Velocity.Y,
				Mathf.MoveToward(Velocity.Z, dir.Z * speed, Acceleration * delta)
			);

			if (dir.LengthSquared() > 0.01f)
				LookAt(GlobalPosition + dir);
		}
		else
		{
			Velocity = new Vector3(
				Mathf.MoveToward(Velocity.X, 0, Acceleration * delta),
				Velocity.Y,
				Mathf.MoveToward(Velocity.Z, 0, Acceleration * delta)
			);
		}

		ApplyGravityAndSlide(delta);
	}

	/// <summary>
	/// Just applies gravity and MoveAndSlide — use in states that don't move horizontally.
	/// </summary>
	public void ApplyGravityAndSlide(float delta)
	{
		if (!IsOnFloor())
			Velocity += GetGravity() * delta;
		MoveAndSlide();
	}

	public void PerformAttack()
	{
		if (Player == null) return;

		if (Mode == AttackMode.Melee)
		{
			Player.GetNodeOrNull<HealthComponent>("HealthComponent")?.TakeDamage(Damage);
		}
		else
		{
			if (_attackRay == null) return;
			_attackRay.TargetPosition = ToLocal(Player.GlobalPosition);
			_attackRay.ForceRaycastUpdate();

			if (_attackRay.IsColliding() && _attackRay.GetCollider() is Node hit)
			{
				hit.GetNodeOrNull<HealthComponent>("HealthComponent")?.TakeDamage(Damage);
				GD.Print($"[{this.Name}] Hit {((Node)hit).Name} for {Damage} damage");
			}
				
		}
	}

	public float DistanceToPlayer() =>
		Player != null ? GlobalPosition.DistanceTo(Player.GlobalPosition) : float.MaxValue;

	public bool IsPlayerInDetectionRange() => DistanceToPlayer() <= DetectionRange;
	public bool IsPlayerInAttackRange() => DistanceToPlayer() <= AttackRange;
}
