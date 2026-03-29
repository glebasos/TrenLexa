using Godot;
using System;

public partial class Player : CharacterBody3D
{
	[Export] public float WalkSpeed = 5.0f;
	[Export] public float SprintSpeed = 8.5f;
	[Export] public float CrouchSpeed = 2.5f;
	[Export] public float ProneSpeed = 1.2f;
	[Export] public float JumpVelocity = 4.5f;
	[Export] public float MouseSensitivity = 0.002f;

	[ExportGroup("Acceleration")]
	[Export] public float GroundAcceleration = 50.0f;
	[Export] public float GroundDeceleration = 60.0f;
	[Export] public float AirAcceleration = 20.0f;
	[Export] public float AirDeceleration = 10.0f;

	[ExportGroup("Lean")]
	[Export] public float LeanAngle = 15.0f;
	[Export] public float LeanOffset = 0.3f;
	[Export] public float LeanSpeed = 8.0f;

	[ExportGroup("Stance")]
	[Export] public float StandingHeight = 1.0f;
	[Export] public float CrouchHeight = 0.5f;
	[Export] public float ProneHeight = 0.25f;
	[Export] public float StandingHeadY = 0.75f;
	[Export] public float CrouchHeadY = 0.25f;
	[Export] public float ProneHeadY = -0.15f;
	[Export] public float StanceTransitionSpeed = 10.0f;

	private enum Stance { Standing, Crouching, Prone }
	private Stance _currentStance = Stance.Standing;
	private Stance _desiredStance = Stance.Standing;

	public bool IsCrouching => _currentStance == Stance.Crouching || _currentStance == Stance.Prone;
	public Camera3D Camera => _camera;
	public WeaponManager WeaponManager => _weaponManager;

	private Node3D _head;
	private Camera3D _camera;
	private WeaponManager _weaponManager;
	private CollisionShape3D _collisionShape;
	private CapsuleShape3D _capsule;
	private RayCast3D _ceilingCheck;
	private float _currentLean = 0.0f;
	
	private HealthComponent _health;


	public override void _Ready()
	{
		_head = GetNode<Node3D>("Head");
		_camera = GetNode<Camera3D>("Head/Camera3D");
		_collisionShape = GetNode<CollisionShape3D>("CollisionShape3D");
		_capsule = (CapsuleShape3D)_collisionShape.Shape;
		_ceilingCheck = GetNode<RayCast3D>("CeilingCheck");
		_weaponManager = GetNodeOrNull<WeaponManager>("Head/Camera3D/WeaponManager");
		
		_health = GetNode<HealthComponent>("HealthComponent");
		_health.Died += OnDied;
		_health.HealthChanged += OnHealthChanged;


		Input.MouseMode = Input.MouseModeEnum.Captured;
	}
	
	private void OnDied() { /* play death anim, respawn, etc */ }
	private void OnHealthChanged(float current, float max) { /* update HUD */ }


	public override void _UnhandledInput(InputEvent @event)
	{
		// Mouse look
		if (@event is InputEventMouseMotion mouseMotion)
		{
			RotateY(-mouseMotion.Relative.X * MouseSensitivity);
			_head.RotateX(-mouseMotion.Relative.Y * MouseSensitivity);
			_head.Rotation = new Vector3(
				Mathf.Clamp(_head.Rotation.X, Mathf.DegToRad(-89f), Mathf.DegToRad(89f)),
				_head.Rotation.Y,
				_head.Rotation.Z
			);
		}

		// Toggle mouse capture with Escape
		if (@event.IsActionPressed("ui_cancel"))
		{
			Input.MouseMode = Input.MouseMode == Input.MouseModeEnum.Captured
				? Input.MouseModeEnum.Visible
				: Input.MouseModeEnum.Captured;
		}

		// Stance input — sets desired, actual resolved in UpdateStance
		if (@event.IsActionPressed("crouch"))
		{
			_desiredStance = _desiredStance == Stance.Crouching ? Stance.Standing : Stance.Crouching;
		}
		if (@event.IsActionPressed("prone"))
		{
			_desiredStance = _desiredStance == Stance.Prone ? Stance.Standing : Stance.Prone;
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		Vector3 velocity = Velocity;

		// Check if we can stand up
		UpdateStance(dt);

		// Gravity
		if (!IsOnFloor())
		{
			velocity += GetGravity() * dt;
		}

		// Jump (only when standing or crouching, not prone)
		if (Input.IsActionJustPressed("ui_accept") && IsOnFloor() && _currentStance != Stance.Prone)
		{
			velocity.Y = JumpVelocity;
		}

		// Speed based on stance
		float speed = _currentStance switch
		{
			Stance.Crouching => CrouchSpeed,
			Stance.Prone => ProneSpeed,
			_ => Input.IsActionPressed("sprint") ? SprintSpeed : WalkSpeed,
		};

		// Slow down when aiming
		if (_weaponManager?.IsAiming == true && _weaponManager.CurrentWeapon?.Data != null)
			speed *= _weaponManager.CurrentWeapon.Data.AdsSpeedMultiplier;

		// Movement
		Vector2 inputDir = Input.GetVector("move_left", "move_right", "move_forward", "move_backwards");
		Vector3 direction = (Transform.Basis * new Vector3(inputDir.X, 0, inputDir.Y)).Normalized();

		float accel;
		if (IsOnFloor())
			accel = direction != Vector3.Zero ? GroundAcceleration : GroundDeceleration;
		else
			accel = direction != Vector3.Zero ? AirAcceleration : AirDeceleration;

		Vector3 targetVelocity = direction * speed;
		Vector3 horizontalVelocity = new Vector3(velocity.X, 0, velocity.Z);
		horizontalVelocity = horizontalVelocity.MoveToward(new Vector3(targetVelocity.X, 0, targetVelocity.Z), accel * dt);
		velocity.X = horizontalVelocity.X;
		velocity.Z = horizontalVelocity.Z;

		// Lean
		float leanInput = 0.0f;
		if (Input.IsActionPressed("lean_left")) leanInput += 1.0f;
		if (Input.IsActionPressed("lean_right")) leanInput -= 1.0f;

		_currentLean = Mathf.MoveToward(_currentLean, leanInput, LeanSpeed * dt);

		_camera.Rotation = new Vector3(
			_camera.Rotation.X,
			_camera.Rotation.Y,
			Mathf.DegToRad(LeanAngle * _currentLean)
		);
		_camera.Position = new Vector3(LeanOffset * -_currentLean, 0, 0);

		Velocity = velocity;
		MoveAndSlide();
	}

	private void UpdateStance(float delta)
	{
		// Resolve desired → current: only block going to a taller stance if ceiling is in the way
		if (StanceHeight(_desiredStance) > StanceHeight(_currentStance))
		{
			// Wants to stand up — only allow if ceiling is clear
			if (!_ceilingCheck.IsColliding())
				_currentStance = _desiredStance;
			// Otherwise keep current stance, never force a different one
		}
		else
		{
			_currentStance = _desiredStance;
		}

		float targetHeight = StanceHeight(_currentStance);
		float targetHeadY = StanceHeadY(_currentStance);

		float prevHeight = _capsule.Height;

		// Smoothly interpolate collision shape height
		_capsule.Height = Mathf.MoveToward(_capsule.Height, targetHeight, StanceTransitionSpeed * delta);

		float heightChange = prevHeight - _capsule.Height; // positive when shrinking

		// Always pin collision shape bottom
		_collisionShape.Position = new Vector3(0, _capsule.Height / 2.0f, 0);

		if (!IsOnFloor() && heightChange > 0)
		{
			// Crouch-jump: lift the entire body up so feet pull up
			var pos = GlobalPosition;
			pos.Y += heightChange;
			GlobalPosition = pos;

			// Compensate head down so camera stays at the same world position
			var headPos = _head.Position;
			headPos.Y -= heightChange;
			_head.Position = headPos;
		}

		// Smoothly move head toward target
		var hp = _head.Position;
		hp.Y = Mathf.MoveToward(hp.Y, targetHeadY, StanceTransitionSpeed * delta);
		_head.Position = hp;

		// Update ceiling check: cast from top of capsule upward
		_ceilingCheck.Position = new Vector3(0, _capsule.Height, 0);
		_ceilingCheck.TargetPosition = new Vector3(0, StanceHeight(Stance.Standing) - _capsule.Height + 0.1f, 0);
	}

	private float StanceHeight(Stance stance) => stance switch
	{
		Stance.Crouching => CrouchHeight,
		Stance.Prone => ProneHeight,
		_ => StandingHeight,
	};

	private float StanceHeadY(Stance stance) => stance switch
	{
		Stance.Crouching => CrouchHeadY,
		Stance.Prone => ProneHeadY,
		_ => StandingHeadY,
	};
}
