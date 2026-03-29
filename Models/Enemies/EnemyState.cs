using Godot;

public abstract partial class EnemyState : Node
{
	protected EnemyBase Enemy { get; private set; }
	protected StateMachine StateMachine { get; private set; }

	public override void _Ready()
	{
		StateMachine = GetParent<StateMachine>();
		Enemy = StateMachine.GetParent<EnemyBase>();
	}

	public virtual void Enter() { }
	public virtual void Exit() { }
	public virtual void Update(float delta) { }
	public virtual void PhysicsUpdate(float delta) { }
}
