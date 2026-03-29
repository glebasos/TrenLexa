using Godot;
using System.Collections.Generic;

public partial class StateMachine : Node
{
	[Export] public string InitialState = "IdleState";

	public EnemyState CurrentState { get; private set; }

	private readonly Dictionary<string, EnemyState> _states = new();

	public override void _Ready()
	{
		foreach (var child in GetChildren())
		{
			if (child is EnemyState state)
				_states[child.Name] = state;
		}

		// Defer so EnemyBase._Ready() runs first
		Callable.From(() => TransitionTo(InitialState)).CallDeferred();
	}

	public void TransitionTo(string stateName)
	{
		if (!_states.TryGetValue(stateName, out var next) || next == CurrentState) return;

		CurrentState?.Exit();
		CurrentState = next;
		CurrentState.Enter();
	}

	public override void _Process(double delta) => CurrentState?.Update((float)delta);
	public override void _PhysicsProcess(double delta) => CurrentState?.PhysicsUpdate((float)delta);
}
