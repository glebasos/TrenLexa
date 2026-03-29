using Godot;

public partial class HealthComponent : Node
{
	[Signal] public delegate void DamagedEventHandler(float amount, float currentHealth);
	[Signal] public delegate void HealedEventHandler(float amount, float currentHealth);
	[Signal] public delegate void DiedEventHandler();
	[Signal] public delegate void HealthChangedEventHandler(float currentHealth, float maxHealth);

	[Export] public float MaxHealth = 100.0f;
	[Export] public bool DestroyOnDeath = false;

	public float CurrentHealth { get; private set; }
	public bool IsDead { get; private set; }
	public float HealthPercent => MaxHealth > 0 ? CurrentHealth / MaxHealth : 0f;

	public override void _Ready()
	{
		CurrentHealth = MaxHealth;
	}

	public void TakeDamage(float amount)
	{
		if (IsDead || amount <= 0) return;

		CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
		EmitSignal(SignalName.Damaged, amount, CurrentHealth);
		EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);

		if (CurrentHealth <= 0)
			Die();
	}

	public void Heal(float amount)
	{
		if (IsDead || amount <= 0) return;

		float previous = CurrentHealth;
		CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
		float healed = CurrentHealth - previous;

		if (healed > 0)
		{
			EmitSignal(SignalName.Healed, healed, CurrentHealth);
			EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
		}
	}

	public void SetHealth(float value)
	{
		float clamped = Mathf.Clamp(value, 0, MaxHealth);
		if (Mathf.IsEqualApprox(clamped, CurrentHealth)) return;

		CurrentHealth = clamped;
		EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);

		if (CurrentHealth <= 0 && !IsDead)
			Die();
	}

	public void Revive(float healthAmount = -1)
	{
		if (!IsDead) return;

		IsDead = false;
		CurrentHealth = healthAmount < 0 ? MaxHealth : Mathf.Clamp(healthAmount, 1, MaxHealth);
		EmitSignal(SignalName.HealthChanged, CurrentHealth, MaxHealth);
	}

	private void Die()
	{
		IsDead = true;
		EmitSignal(SignalName.Died);

		if (DestroyOnDeath)
			GetParent().QueueFree();
	}
}
