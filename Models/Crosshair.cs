using Godot;

public partial class Crosshair : Control
{
	[ExportGroup("Appearance")]
	[Export] public float LineLength = 8.0f;
	[Export] public float LineThickness = 2.0f;
	[Export] public float BaseGap = 4.0f;
	[Export] public Color CrosshairColor = new Color(1, 1, 1, 0.9f);
	[Export] public bool ShowDot = true;
	[Export] public float DotRadius = 1.5f;
	[Export] public bool ShowOutline = true;
	[Export] public float OutlineThickness = 1.0f;
	[Export] public Color OutlineColor = new Color(0, 0, 0, 0.6f);

	[ExportGroup("Spread")]
	[Export] public float MoveSpread = 12.0f;
	[Export] public float SprintSpread = 20.0f;
	[Export] public float CrouchMultiplier = 0.5f;
	[Export] public float WeaponSpreadScale = 3.0f; // pixels per degree of weapon spread
	[Export] public float SpreadExpandSpeed = 25.0f;
	[Export] public float SpreadRecoverSpeed = 40.0f;

	private float _currentSpread = 0.0f;
	private float _adsAlpha = 1.0f; // 1 = fully visible, 0 = hidden (ADS)
	private CharacterBody3D _player;

	public override void _Ready()
	{
		_player = GetNode<CharacterBody3D>("../..");
		// Ensure we redraw every frame
		SetProcess(true);
	}

	public override void _Process(double delta)
	{
		if (_player == null) return;

		// Calculate target spread from player velocity
		Vector3 vel = _player.Velocity;
		float horizontalSpeed = new Vector2(vel.X, vel.Z).Length();

		float targetSpread = 0.0f;
		if (horizontalSpeed > 0.5f)
		{
			targetSpread = Mathf.Lerp(MoveSpread, SprintSpread,
				Mathf.Clamp(horizontalSpeed / 8.5f, 0, 1));
		}

		// Tighter when crouching, add weapon spread
		if (_player is Player player)
		{
			if (player.IsCrouching)
				targetSpread *= CrouchMultiplier;

			// Add weapon spread
			if (player.WeaponManager?.CurrentWeapon != null)
				targetSpread += player.WeaponManager.CurrentSpread * WeaponSpreadScale;

			// Fade out during ADS
			float adsTarget = player.WeaponManager?.IsAiming == true ? 0.0f : 1.0f;
			_adsAlpha = Mathf.Lerp(_adsAlpha, adsTarget, 1.0f - Mathf.Exp(-12.0f * (float)delta));
		}

		float speed = targetSpread > _currentSpread ? SpreadExpandSpeed : SpreadRecoverSpeed;
		_currentSpread = Mathf.Lerp(_currentSpread, targetSpread, 1.0f - Mathf.Exp(-speed * (float)delta));

		Modulate = new Color(1, 1, 1, _adsAlpha);
		QueueRedraw();
	}

	public override void _Draw()
	{
		Vector2 center = GetViewportRect().Size / 2.0f;
		float gap = BaseGap + _currentSpread;
		float totalThickness = LineThickness + (ShowOutline ? OutlineThickness * 2 : 0);

		if (ShowOutline)
		{
			float outTotal = LineThickness + OutlineThickness * 2;
			// Top
			DrawLine(center + new Vector2(0, -gap), center + new Vector2(0, -gap - LineLength), OutlineColor, outTotal);
			// Bottom
			DrawLine(center + new Vector2(0, gap), center + new Vector2(0, gap + LineLength), OutlineColor, outTotal);
			// Left
			DrawLine(center + new Vector2(-gap, 0), center + new Vector2(-gap - LineLength, 0), OutlineColor, outTotal);
			// Right
			DrawLine(center + new Vector2(gap, 0), center + new Vector2(gap + LineLength, 0), OutlineColor, outTotal);

			if (ShowDot)
				DrawCircle(center, DotRadius + OutlineThickness, OutlineColor);
		}

		// Top
		DrawLine(center + new Vector2(0, -gap), center + new Vector2(0, -gap - LineLength), CrosshairColor, LineThickness);
		// Bottom
		DrawLine(center + new Vector2(0, gap), center + new Vector2(0, gap + LineLength), CrosshairColor, LineThickness);
		// Left
		DrawLine(center + new Vector2(-gap, 0), center + new Vector2(-gap - LineLength, 0), CrosshairColor, LineThickness);
		// Right
		DrawLine(center + new Vector2(gap, 0), center + new Vector2(gap + LineLength, 0), CrosshairColor, LineThickness);

		if (ShowDot)
			DrawCircle(center, DotRadius, CrosshairColor);
	}
}
