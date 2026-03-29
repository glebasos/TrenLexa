using Godot;

public enum WeaponState { Idle, Firing, Reloading }

public partial class Weapon : Node3D
{
	[Signal] public delegate void FiredEventHandler();
	[Signal] public delegate void ReloadedEventHandler();
	[Signal] public delegate void AmmoChangedEventHandler(int currentMag, int reserve);

	public WeaponData Data { get; private set; }
	public int CurrentAmmo { get; private set; }
	public int ReserveAmmo { get; private set; }
	public WeaponState State { get; private set; } = WeaponState.Idle;

	private double _fireCooldown;
	private double _reloadTimer;
	private int _burstRemaining;

	public void Initialize(WeaponData data)
	{
		Data = data;
		CurrentAmmo = data.MagazineSize;
		ReserveAmmo = data.MaxReserveAmmo;
	}

	public override void _Process(double delta)
	{
		if (_fireCooldown > 0)
			_fireCooldown -= delta;

		if (State == WeaponState.Reloading)
		{
			_reloadTimer -= delta;
			if (_reloadTimer <= 0)
				FinishReload();
		}

		// Handle burst fire continuation
		if (_burstRemaining > 0 && _fireCooldown <= 0)
		{
			ExecuteShot();
			_burstRemaining--;
		}
	}

	/// <summary>
	/// Attempts to fire. Returns true if a shot was fired.
	/// </summary>
	public bool TryFire(RayCast3D ray)
	{
		if (State == WeaponState.Reloading) return false;
		if (_fireCooldown > 0) return false;
		if (CurrentAmmo <= 0) return false;

		ExecuteShot();

		// Start burst if burst mode
		if (Data.Mode == FireMode.Burst)
			_burstRemaining = Data.BurstCount - 1; // -1 because we already fired once

		return true;
	}

	private void ExecuteShot()
	{
		CurrentAmmo--;
		_fireCooldown = 60.0 / Data.FireRate;
		State = WeaponState.Firing;

		EmitSignal(SignalName.Fired);
		EmitSignal(SignalName.AmmoChanged, CurrentAmmo, ReserveAmmo);

		if (CurrentAmmo <= 0)
			_burstRemaining = 0;
	}

	/// <summary>
	/// Returns true if fire input should keep triggering (auto/burst).
	/// </summary>
	public bool IsAutomatic => Data.Mode == FireMode.Auto;

	public void StartReload()
	{
		if (State == WeaponState.Reloading) return;
		if (CurrentAmmo >= Data.MagazineSize) return;
		if (ReserveAmmo <= 0) return;

		State = WeaponState.Reloading;
		_reloadTimer = Data.ReloadTime;
		_burstRemaining = 0;
	}

	private void FinishReload()
	{
		int needed = Data.MagazineSize - CurrentAmmo;
		int toLoad = Mathf.Min(needed, ReserveAmmo);
		CurrentAmmo += toLoad;
		ReserveAmmo -= toLoad;

		State = WeaponState.Idle;
		EmitSignal(SignalName.Reloaded);
		EmitSignal(SignalName.AmmoChanged, CurrentAmmo, ReserveAmmo);
	}

	public void CancelReload()
	{
		if (State == WeaponState.Reloading)
			State = WeaponState.Idle;
	}
}
