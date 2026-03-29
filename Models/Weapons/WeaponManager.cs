using Godot;
using Godot.Collections;
using System.Collections.Generic;

public partial class WeaponManager : Node3D
{
	[Export] public Array<WeaponData> StartingWeapons = new();

	[ExportGroup("Sway")]
	[Export] public float SwayAmount = 0.04f;
	[Export] public float SwayRotationAmount = 3.0f;
	[Export] public float SwayFrequency = 12.0f; // spring frequency — higher = faster return, always no-oscillation
	[Export] public float SwayClamp = 0.06f;
	[Export] public float AdsSwayScale = 0.25f;

	[ExportGroup("Movement Bob")]
	[Export] public float BobFrequency = 8.0f;
	[Export] public float BobAmplitude = 0.005f;
	[Export] public float BobRotationAmount = 0.5f;   // degrees
	[Export] public float StrafeTiltAmount = 4.0f;    // degrees
	[Export] public float AdsBobScale = 0.3f;

	public Weapon CurrentWeapon => _currentIndex >= 0 && _currentIndex < _weapons.Count ? _weapons[_currentIndex] : null;
	public Node3D ActiveModel => _activeModel;
	public Marker3D Muzzle => _activeModel?.GetNodeOrNull<Marker3D>("Muzzle");
	public AnimationPlayer WeaponAnimator => _activeModel?.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
	public bool IsAiming { get; private set; }
	public float CurrentSpread { get; private set; }

	private readonly List<Weapon> _weapons = new();
	private int _currentIndex = -1;

	private Camera3D _camera;
	private RayCast3D _ray;
	private Player _player;
	private float _defaultFov;
	private float _currentRecoil;
	private Node3D _activeModel;

	private Vector2 _mouseDelta;
	private Vector3 _swayPosition;
	private Vector3 _swayRotation;
	private Vector3 _swayPosVelocity;
	private Vector3 _swayRotVelocity;

	private float _bobTimer;
	private float _bobAmplitude;   // smoothly scaled by speed
	private float _strafeTilt;
	private float _strafeTiltVel;
	private float _adsProgress;    // 0 = hip, 1 = fully aimed

	public override void _Ready()
	{
		_camera = GetParent<Camera3D>();
		_player = _camera.GetParent().GetParent<Player>();
		_defaultFov = _camera.Fov;

		// Create hitscan raycast
		_ray = new RayCast3D();
		_ray.Enabled = true;
		_ray.TargetPosition = new Vector3(0, 0, -200);
		_ray.CollisionMask = 0xFFFFFFFF;
		_camera.CallDeferred(Node.MethodName.AddChild, _ray);

		// Initialize starting weapons
		foreach (var data in StartingWeapons)
		{
			AddWeapon(data);
		}

		if (_weapons.Count > 0)
			SwitchTo(0);
	}

	public void AddWeapon(WeaponData data)
	{
		var weapon = new Weapon();
		weapon.Initialize(data);
		weapon.Fired += () => OnWeaponFired(weapon);
		CallDeferred(Node.MethodName.AddChild, weapon);
		_weapons.Add(weapon);
		weapon.SetProcess(false); // only active weapon processes
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseMotion motion)
			_mouseDelta = motion.Relative;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (CurrentWeapon == null) return;

		// Fire
		if (@event.IsActionPressed("fire"))
		{
			CurrentWeapon.TryFire(_ray);
		}

		// ADS
		if (@event.IsActionPressed("aim"))
			IsAiming = true;
		if (@event.IsActionReleased("aim"))
			IsAiming = false;

		// Reload
		if (@event.IsActionPressed("reload"))
		{
			CurrentWeapon.StartReload();
			// Play fire animation if available
			var anim = WeaponAnimator;
			if (anim != null && anim.HasAnimation("Reload"))
				anim.Play("Reload");
		}
			

		// Weapon switching — scroll wheel
		if (@event.IsActionPressed("next_weapon"))
			CycleWeapon(1);
		if (@event.IsActionPressed("prev_weapon"))
			CycleWeapon(-1);

		// Weapon switching — number keys
		if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
		{
			int num = (int)keyEvent.Keycode - (int)Key.Key1;
			if (num >= 0 && num < _weapons.Count)
				SwitchTo(num);
		}
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		if (CurrentWeapon == null) return;

		// Auto-fire (hold LMB)
		if (CurrentWeapon.IsAutomatic && Input.IsActionPressed("fire"))
		{
			CurrentWeapon.TryFire(_ray);
		}

		// ADS progress (0 = hip, 1 = aimed) — drives both FOV and weapon position
		float adsSmooth = 1.0f - Mathf.Exp(-CurrentWeapon.Data.AdsSpeed * dt);
		_adsProgress = Mathf.Lerp(_adsProgress, IsAiming ? 1f : 0f, adsSmooth);

		// ADS FOV — derived from zoom factor so it's base-FOV-independent
		float adsFov    = 2f * Mathf.RadToDeg(Mathf.Atan(Mathf.Tan(Mathf.DegToRad(_defaultFov) * 0.5f) / CurrentWeapon.Data.AdsZoom));
		_camera.Fov     = Mathf.Lerp(_defaultFov, adsFov, _adsProgress);

		// Update hitscan ray range
		_ray.TargetPosition = new Vector3(0, 0, -CurrentWeapon.Data.Range);

		// Calculate current spread
		float baseSpread = IsAiming ? CurrentWeapon.Data.AdsSpread : CurrentWeapon.Data.HipSpread;
		CurrentSpread = baseSpread;

		// Recoil recovery
		_currentRecoil = Mathf.MoveToward(_currentRecoil, 0, CurrentWeapon.Data.RecoilRecovery * dt);
		CurrentSpread += _currentRecoil;

		// Weapon sway
		UpdateMovementSway(dt);
		UpdateSway(dt);
	}

	private void UpdateSway(float dt)
	{
		if (_activeModel == null) return;

		float scale = IsAiming ? AdsSwayScale : 1.0f;

		// Target is only driven by mouse input — snaps to offset then returns to zero
		Vector3 targetPos = new Vector3(
			Mathf.Clamp(-_mouseDelta.X * SwayAmount, -SwayClamp, SwayClamp),
			Mathf.Clamp(-_mouseDelta.Y * SwayAmount, -SwayClamp, SwayClamp),
			0f) * scale;

		Vector3 targetRot = new Vector3(
			-_mouseDelta.Y * SwayRotationAmount,
			-_mouseDelta.X * SwayRotationAmount,
			 _mouseDelta.X * SwayRotationAmount) * scale;

		// Critically damped spring: stiffness = f², damping = 2f → no overshoot, no oscillation
		float stiffness = SwayFrequency * SwayFrequency;
		float damping   = 2.0f * SwayFrequency;

		_swayPosVelocity += (-stiffness * (_swayPosition - targetPos) - damping * _swayPosVelocity) * dt;
		_swayPosition    += _swayPosVelocity * dt;

		_swayRotVelocity += (-stiffness * (_swayRotation - targetRot) - damping * _swayRotVelocity) * dt;
		_swayRotation    += _swayRotVelocity * dt;

		// Lerp between hip and ADS base transforms, then layer sway/bob on top
		Vector3 basePos = CurrentWeapon.Data.ViewmodelPosition.Lerp(CurrentWeapon.Data.AdsPosition, _adsProgress);
		Vector3 baseRot = CurrentWeapon.Data.ViewmodelRotation.Lerp(CurrentWeapon.Data.AdsRotation, _adsProgress);

		_activeModel.Position        = basePos + _swayPosition + _bobOffset;
		_activeModel.RotationDegrees = baseRot + _swayRotation + _bobRotOffset + new Vector3(0, 0, _strafeTilt);

		_mouseDelta = Vector2.Zero;
	}

	private Vector3 _bobOffset;
	private Vector3 _bobRotOffset;

	private void UpdateMovementSway(float dt)
	{
		if (_player == null) return;

		Vector3 vel       = _player.Velocity;
		float horizSpeed  = new Vector2(vel.X, vel.Z).Length();
		bool  onFloor     = _player.IsOnFloor();
		float adsScale    = IsAiming ? AdsBobScale : 1.0f;

		// Advance bob timer only while grounded and moving
		if (onFloor && horizSpeed > 0.1f)
			_bobTimer += horizSpeed * BobFrequency * dt;

		// Smooth amplitude toward target so bob fades when stopping
		float targetAmp = (onFloor && horizSpeed > 0.1f)
			? (horizSpeed / _player.WalkSpeed) * BobAmplitude * adsScale
			: 0f;
		_bobAmplitude = Mathf.Lerp(_bobAmplitude, targetAmp, 1.0f - Mathf.Exp(-10.0f * dt));

		float ampNorm = BobAmplitude > 0f ? _bobAmplitude / BobAmplitude : 0f;
		float bob     = Mathf.Sin(_bobTimer);

		_bobOffset = new Vector3(
			Mathf.Sin(_bobTimer * 0.5f) * _bobAmplitude,
			Mathf.Abs(bob)              * _bobAmplitude,
			0f);

		_bobRotOffset = new Vector3(
			 bob                        * BobRotationAmount,
			 Mathf.Sin(_bobTimer * 0.5f) * BobRotationAmount * 0.5f,
			 0f) * ampNorm;

		// Strafe tilt — lateral velocity in player local space drives a spring
		float lateralVel  = _player.Transform.Basis.X.Dot(vel);
		float targetTilt  = -lateralVel * StrafeTiltAmount / _player.WalkSpeed * adsScale;
		float stiffness   = SwayFrequency * SwayFrequency;
		float damping     = 2.0f * SwayFrequency;
		_strafeTiltVel   += (-stiffness * (_strafeTilt - targetTilt) - damping * _strafeTiltVel) * dt;
		_strafeTilt      += _strafeTiltVel * dt;
	}

	private void OnWeaponFired(Weapon weapon)
	{
		// Apply recoil to camera
		var head = _camera.GetParent<Node3D>();
		float verticalKick = -Mathf.DegToRad(weapon.Data.RecoilVertical);
		float horizontalKick = Mathf.DegToRad((float)GD.RandRange(-weapon.Data.RecoilHorizontal, weapon.Data.RecoilHorizontal));

		head.RotateX(verticalKick);
		head.Rotation = new Vector3(
			Mathf.Clamp(head.Rotation.X, Mathf.DegToRad(-89f), Mathf.DegToRad(89f)),
			head.Rotation.Y,
			head.Rotation.Z
		);
		head.GetParent<Node3D>().RotateY(horizontalKick);

		_currentRecoil += weapon.Data.RecoilVertical;

		// Play fire animation if available
		var anim = WeaponAnimator;
		if (anim != null && anim.HasAnimation("Shoot"))
			anim.Play("Shoot");

		// Hitscan hit detection
		PerformHitscan(weapon);
	}

	private void PerformHitscan(Weapon weapon)
	{
		// Apply spread to ray direction
		float spread = CurrentSpread;
		float spreadX = Mathf.DegToRad((float)GD.RandRange(-spread, spread));
		float spreadY = Mathf.DegToRad((float)GD.RandRange(-spread, spread));

		_ray.TargetPosition = new Vector3(
			Mathf.Tan(spreadX) * weapon.Data.Range,
			Mathf.Tan(spreadY) * weapon.Data.Range,
			-weapon.Data.Range
		);

		_ray.ForceRaycastUpdate();

		if (_ray.IsColliding())
		{
			var collider = _ray.GetCollider();
			var hitPoint = _ray.GetCollisionPoint();
			var hitNormal = _ray.GetCollisionNormal();

			GD.Print($"[{weapon.Data.WeaponName}] Hit {((Node)collider).Name} at {hitPoint} for {weapon.Data.Damage} damage");

			ApplyDamage(collider, weapon.Data.Damage);

			for (int i = 1; i < weapon.Data.PelletsPerShot; i++)
			{
				// Additional pellets for shotguns
				float pelletX = Mathf.DegToRad((float)GD.RandRange(-spread, spread));
				float pelletY = Mathf.DegToRad((float)GD.RandRange(-spread, spread));
				_ray.TargetPosition = new Vector3(
					Mathf.Tan(pelletX) * weapon.Data.Range,
					Mathf.Tan(pelletY) * weapon.Data.Range,
					-weapon.Data.Range
				);
				_ray.ForceRaycastUpdate();
				if (_ray.IsColliding())
				{
					var pelletCollider = _ray.GetCollider();
					GD.Print($"  Pellet hit {((Node)pelletCollider).Name} for {weapon.Data.Damage} damage");
					ApplyDamage(pelletCollider, weapon.Data.Damage);
				}
			}
		}

		// Reset ray to straight
		_ray.TargetPosition = new Vector3(0, 0, -weapon.Data.Range);
	}

	private void ApplyDamage(GodotObject collider, float damage)
	{
		if (collider is Node node)
			node.GetNodeOrNull<HealthComponent>("HealthComponent")?.TakeDamage(damage);
	}

	private void SwitchTo(int index)
	{
		if (index < 0 || index >= _weapons.Count) return;
		if (index == _currentIndex) return;

		// Deactivate current
		if (CurrentWeapon != null)
		{
			CurrentWeapon.SetProcess(false);
			CurrentWeapon.CancelReload();
		}

		// Remove old model
		if (_activeModel != null)
		{
			_activeModel.QueueFree();
			_activeModel = null;
		}

		_currentIndex = index;
		IsAiming = false;
		_currentRecoil = 0;
		_swayPosition    = Vector3.Zero;
		_swayRotation    = Vector3.Zero;
		_swayPosVelocity = Vector3.Zero;
		_swayRotVelocity = Vector3.Zero;
		_bobAmplitude    = 0f;
		_strafeTilt      = 0f;
		_strafeTiltVel   = 0f;
		_adsProgress     = 0f;

		// Activate new
		CurrentWeapon.SetProcess(true);

		// Spawn weapon model if the WeaponData has one assigned
		if (CurrentWeapon.Data.WeaponScene != null)
		{
			_activeModel = CurrentWeapon.Data.WeaponScene.Instantiate<Node3D>();
			_activeModel.Position = CurrentWeapon.Data.ViewmodelPosition;
			_activeModel.RotationDegrees = CurrentWeapon.Data.ViewmodelRotation;
			AddChild(_activeModel);
		}

		GD.Print($"Switched to: {CurrentWeapon.Data.WeaponName} [{CurrentWeapon.CurrentAmmo}/{CurrentWeapon.Data.MagazineSize}]");
	}

	private void CycleWeapon(int direction)
	{
		if (_weapons.Count <= 1) return;
		int next = (_currentIndex + direction + _weapons.Count) % _weapons.Count;
		SwitchTo(next);
	}
}
