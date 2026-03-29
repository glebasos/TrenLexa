using Godot;
using System.Collections.Generic;

public partial class PatrolState : EnemyState
{
	[Export] public float WaitDuration = 2.0f;

	private List<Vector3> _points = new();
	private int _currentPoint;
	private float _waitTimer;
	private bool _waiting;

	public override void Enter()
	{
		_points.Clear();
		foreach (var node in Enemy.PatrolPoints)
		{
			if (node != null)
				_points.Add(node.GlobalPosition);
		}

		_currentPoint = 0;
		_waiting = false;

		if (_points.Count > 0)
			Enemy.NavigationAgent.TargetPosition = _points[_currentPoint];
		else
			StateMachine.TransitionTo("IdleState");
	}

	public override void Update(float delta)
	{
		if (Enemy.IsPlayerInDetectionRange())
		{
			StateMachine.TransitionTo("ChaseState");
			return;
		}

		if (_waiting)
		{
			_waitTimer -= delta;
			if (_waitTimer <= 0)
			{
				_waiting = false;
				_currentPoint = (_currentPoint + 1) % _points.Count;
				Enemy.NavigationAgent.TargetPosition = _points[_currentPoint];
			}
			return;
		}

		if (Enemy.NavigationAgent.IsNavigationFinished())
		{
			_waiting = true;
			_waitTimer = WaitDuration;
		}
	}

	public override void PhysicsUpdate(float delta)
	{
		if (!_waiting)
			Enemy.NavigateAndSlide(Enemy.MoveSpeed, delta);
		else
			Enemy.ApplyGravityAndSlide(delta);
	}
}
